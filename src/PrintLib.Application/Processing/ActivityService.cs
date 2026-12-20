using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Import;

namespace PrintLib.Application.Processing;

public sealed record Activity(ImportJobSnapshot? Import, int PendingThumbnails);

/// <summary>What the background workers are doing for the current user.</summary>
public sealed class ActivityService(
    ImportJobs jobs,
    IThumbnailBacklog backlog,
    IOptions<ProcessingOptions> options,
    ICurrentUser currentUser)
{
    public async Task<Activity> GetAsync(CancellationToken cancellationToken)
    {
        var job = jobs.List(currentUser.Id).FirstOrDefault(j => j.IsActive);
        var pending = await backlog.CountAsync(currentUser.Id, options.Value.ThumbnailMaximumBytes, cancellationToken);
        return new Activity(job?.Snapshot(withEntries: false), pending);
    }
}
