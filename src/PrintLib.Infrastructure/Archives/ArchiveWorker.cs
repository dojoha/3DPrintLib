using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PrintLib.Application.Archives;
using PrintLib.Application.Common;
using PrintLib.Application.Library;
using PrintLib.Application.Storage;

namespace PrintLib.Infrastructure.Archives;

/// <summary>Unpacks the received archives one after the other.</summary>
internal sealed class ArchiveWorker(ArchiveJobs jobs, IServiceScopeFactory scopes, IFileStorage storage) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Archives of an earlier run are lost with their jobs; do not keep them.
        storage.DeleteFolder(StorageRoot.LibraryKey, ArchiveService.HiddenFolder);

        await foreach (var job in jobs.Queue.ReadAllAsync(stoppingToken))
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<UserContext>().Id = job.OwnerId;
            await scope.ServiceProvider.GetRequiredService<ArchiveRunner>().RunAsync(job, stoppingToken);
        }
    }
}
