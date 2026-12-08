using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PrintLib.Application.Processing;

namespace PrintLib.Infrastructure.Processing;

/// <summary>Creates missing preview images, several at the same time.</summary>
internal sealed partial class ThumbnailWorker(
    IServiceScopeFactory scopes, IOptions<ProcessingOptions> options, MemoryBudget memory, ILogger<ThumbnailWorker> logger)
    : BackgroundService
{
    private const int BatchSize = 200;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        LogResources(
            settings.Cores, settings.TotalMemoryBytes / 1024 / 1024, memory.Capacity / 1024 / 1024,
            settings.ImportWorkers, settings.ThumbnailWorkers);

        // Not before the application and the database are ready.
        await Task.Delay(Pause, stoppingToken);

        var after = DateTime.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                IReadOnlyList<PendingThumbnail> batch;
                await using (var scope = scopes.CreateAsyncScope())
                {
                    batch = await scope.ServiceProvider.GetRequiredService<IThumbnailBacklog>()
                        .NextAsync(after, settings.ThumbnailMaximumBytes, BatchSize, stoppingToken);
                }

                if (batch.Count == 0)
                {
                    // The next round starts at the beginning and retries what could not be read.
                    after = DateTime.MinValue;
                    await Task.Delay(Pause, stoppingToken);
                    continue;
                }

                await Parallel.ForEachAsync(
                    batch,
                    new ParallelOptions { MaxDegreeOfParallelism = settings.ThumbnailWorkers, CancellationToken = stoppingToken },
                    async (file, cancellationToken) =>
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        await scope.ServiceProvider.GetRequiredService<ThumbnailJob>().RunAsync(file, cancellationToken);
                    });
                after = batch[^1].CreatedAtUtc;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
#pragma warning disable CA1031 // For example the database is not reachable; the worker goes on later.
            catch (Exception exception)
            {
                LogRoundFailed(exception);
                await Task.Delay(Pause, stoppingToken);
            }
#pragma warning restore CA1031
        }
    }

    [LoggerMessage(LogLevel.Information,
        "Background work: {Cores} cores, {TotalMegabytes} MB memory, {BudgetMegabytes} MB for files, "
        + "{ImportWorkers} import and {ThumbnailWorkers} preview workers")]
    private partial void LogResources(int cores, long totalMegabytes, long budgetMegabytes, int importWorkers, int thumbnailWorkers);

    [LoggerMessage(LogLevel.Warning, "Creating preview images failed")]
    private partial void LogRoundFailed(Exception exception);
}
