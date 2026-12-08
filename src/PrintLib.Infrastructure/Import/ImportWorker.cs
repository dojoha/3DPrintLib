using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PrintLib.Application.Import;

namespace PrintLib.Infrastructure.Import;

/// <summary>Runs the queued imports one after the other.</summary>
internal sealed class ImportWorker(ImportJobs jobs, IServiceScopeFactory scopes) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in jobs.Queue.ReadAllAsync(stoppingToken))
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ImportRunner>().RunAsync(job, stoppingToken);
        }
    }
}
