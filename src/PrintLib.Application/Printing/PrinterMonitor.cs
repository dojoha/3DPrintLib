using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PrintLib.Domain.Printing;

namespace PrintLib.Application.Printing;

/// <summary>What the printer says about itself, with all earlier partial reports merged in.</summary>
public sealed record PrinterState(string GcodeState, string JobName, int Percent, int ErrorCode = 0);

/// <summary>
/// Turns printer states into job states. A job is only booked automatically after it was seen printing:
/// the printer keeps reporting FINISH until the next print, and that must not book a newly sliced job.
/// </summary>
public sealed partial class PrinterMonitor(
    IPrintJobRepository jobs,
    ConsumptionBooker booker,
    IOptions<PrintingOptions> options,
    TimeProvider time,
    ILogger<PrinterMonitor> logger)
{
    public async Task HandleAsync(PrinterState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        var code = JobCode.Find(state.JobName, options.Value.NamePattern);
        var job = code is null ? null : await jobs.FindByCodeAsync(null, code, cancellationToken);

        switch (state.GcodeState.ToUpperInvariant())
        {
            case "PREPARE" or "RUNNING" or "PAUSE" or "SLICING":
                await LeaveOthersAsync(job?.Id, cancellationToken);
                if (job is not null)
                {
                    Running(job, state.Percent);
                }

                break;
            case "FINISH" when job is { Status: PrintJobStatus.Printing }:
                await booker.BookAsync(job, 100, PrintJobStatus.Printed, cancellationToken);
                LogBooked(job.Code, job.ProjectName, 100);
                break;
            case "FAILED" when job is { Status: PrintJobStatus.Printing }:
                job.ErrorCode = state.ErrorCode > 0 ? state.ErrorCode : null;
                job.FinishedAtUtc ??= time.GetUtcNow().UtcDateTime;
                // The report of a failure may carry a progress of 0; the last one while printing counts.
                var percent = Math.Max(state.Percent, job.ProgressPercent);
                if (options.Value.AbortBooking == AbortBooking.Ask || !job.HasPlan)
                {
                    job.Status = PrintJobStatus.NeedsReview;
                    job.ProgressPercent = percent;
                    job.Warning = JobWarning.Encode([JobWarning.Of("printAborted")]);
                }
                else
                {
                    await booker.BookAsync(job, percent, PrintJobStatus.Aborted, cancellationToken);
                    LogBooked(job.Code, job.ProjectName, percent);
                }

                break;
            default:
                break;
        }

        await jobs.SaveAsync(cancellationToken);
    }

    private void Running(PrintJob job, int percent)
    {
        if (job.IsBooked || job.Status == PrintJobStatus.Reverted)
        {
            // The same file is printed again: that is a new job with the same plan.
            var next = Repeat(job, time.GetUtcNow().UtcDateTime);
            next.Status = PrintJobStatus.Printing;
            next.ProgressPercent = percent;
            next.StartedAtUtc = time.GetUtcNow().UtcDateTime;
            jobs.Add(next);
            return;
        }

        job.Status = PrintJobStatus.Printing;
        job.ProgressPercent = percent;
        job.StartedAtUtc ??= time.GetUtcNow().UtcDateTime;
    }

    /// <summary>Another print has started, so the end of these was missed.</summary>
    private async Task LeaveOthersAsync(Guid? current, CancellationToken cancellationToken)
    {
        foreach (var other in (await jobs.ListPrintingAsync(cancellationToken)).Where(j => j.Id != current))
        {
            other.Status = PrintJobStatus.NeedsReview;
            other.Warning = JobWarning.Encode([JobWarning.Of("endMissing")]);
        }
    }

    public static PrintJob Repeat(PrintJob job, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(job);
        var next = new PrintJob
        {
            OwnerId = job.OwnerId,
            FileId = job.FileId,
            ProjectName = job.ProjectName,
            Code = job.Code,
            CreatedAtUtc = nowUtc,
            SlicedAtUtc = job.SlicedAtUtc,
            PrintTimeSeconds = job.PrintTimeSeconds,
            Status = job.HasPlan ? PrintJobStatus.Sliced : PrintJobStatus.Opened,
        };
        next.Slots.AddRange(job.Slots.Select(s => new PrintJobSlot
        {
            JobId = next.Id,
            Slot = s.Slot,
            Material = s.Material,
            ColorHex = s.ColorHex,
            SpoolId = s.SpoolId,
            PlannedGrams = s.PlannedGrams,
            PlannedMillimetres = s.PlannedMillimetres,
        }));
        return next;
    }

    [LoggerMessage(LogLevel.Information, "Booked print job {Code} ({Project}) at {Percent} %")]
    private partial void LogBooked(string code, string project, int percent);
}
