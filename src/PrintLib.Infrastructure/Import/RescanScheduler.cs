using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Import;

namespace PrintLib.Infrastructure.Import;

internal sealed class RescanOptions
{
    /// <summary>Environment variable IMPORT_RESCAN_MINUTES.</summary>
    public int IntervalMinutes { get; set; } = 60;
}

/// <summary>Queues a new import for every directory with rescan enabled once the interval has passed.</summary>
internal sealed partial class RescanScheduler(
    ImportJobs jobs,
    IServiceScopeFactory scopes,
    IOptions<RescanOptions> options,
    TimeProvider time,
    ILogger<RescanScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await QueueDueAsync(stoppingToken);
            }
#pragma warning disable CA1031 // The next tick tries again, for example after a database outage.
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailed(exception);
            }
#pragma warning restore CA1031
        }
    }

    private async Task QueueDueAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var now = time.GetUtcNow().UtcDateTime;
        var due = await scope.ServiceProvider.GetRequiredService<IImportStore>()
            .ListDueSourcesAsync(now.AddMinutes(-options.Value.IntervalMinutes), cancellationToken);
        foreach (var source in due)
        {
            var job = new ImportJob
            {
                OwnerId = source.OwnerId,
                RootKey = source.RootKey,
                Folder = source.Folder,
                Settings = source.Settings,
                DryRun = false,
                CreatedAtUtc = now,
            };
            try
            {
                jobs.Enqueue(job);
            }
            catch (AppException)
            {
                // The user has an import running; the source stays due.
                job.Dispose();
            }
        }
    }

    [LoggerMessage(LogLevel.Error, "Rescan could not be scheduled")]
    private partial void LogFailed(Exception exception);
}
