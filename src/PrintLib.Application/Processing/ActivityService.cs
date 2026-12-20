using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Import;
using PrintLib.Application.Printing;

namespace PrintLib.Application.Processing;

/// <summary>What the printer is doing, in short.</summary>
public sealed record PrinterActivity(string State, string JobName, int Percent, int? RemainingMinutes);

/// <summary>The newest end of a print, so that the browser can say it once.</summary>
public sealed record PrinterEventDto(PrintEventKind Kind, string JobName, int ErrorCode, DateTime AtUtc);

public sealed record Activity(
    ImportJobSnapshot? Import, int PendingThumbnails, PrinterActivity? Printer = null, PrinterEventDto? PrinterEvent = null);

/// <summary>What the background workers are doing for the current user.</summary>
public sealed class ActivityService(
    ImportJobs jobs,
    IThumbnailBacklog backlog,
    IOptions<ProcessingOptions> options,
    ICurrentUser currentUser,
    PrinterStatusStore printer)
{
    public async Task<Activity> GetAsync(CancellationToken cancellationToken)
    {
        var job = jobs.List(currentUser.Id).FirstOrDefault(j => j.IsActive);
        var pending = await backlog.CountAsync(currentUser.Id, options.Value.ThumbnailMaximumBytes, cancellationToken);
        var status = printer.Status;
        var last = printer.LastEvent;
        return new Activity(
            job?.Snapshot(withEntries: false),
            pending,
            status is { IsPrinting: true }
                ? new PrinterActivity(status.GcodeState, status.JobName, status.Percent, status.RemainingMinutes)
                : null,
            last is null ? null : new PrinterEventDto(last.Kind, last.JobName, last.ErrorCode, last.AtUtc));
    }
}
