using System.Globalization;
using PrintLib.Application.Filaments;
using PrintLib.Domain.Printing;

namespace PrintLib.Application.Printing;

/// <summary>The only place that moves filament between stock and jobs. The caller saves.</summary>
public sealed class ConsumptionBooker(IFilamentRepository filaments, TimeProvider time)
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Does nothing if the job is already booked, so every consumption is booked once.</summary>
    public async Task BookAsync(PrintJob job, int percent, PrintJobStatus result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.IsBooked)
        {
            return;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var share = Math.Clamp(percent, 0, 100);
        var warnings = new List<string>();
        foreach (var slot in job.Slots.Where(s => s.PlannedGrams > 0).OrderBy(s => s.Slot))
        {
            var wanted = Math.Round(slot.PlannedGrams!.Value * share / 100, 1, MidpointRounding.AwayFromZero);
            if (wanted == 0)
            {
                continue;
            }

            var spool = slot.SpoolId is { } id ? await filaments.FindSpoolAsync(job.OwnerId, id, cancellationToken) : null;
            if (spool is null)
            {
                warnings.Add(Text($"Slot {slot.Slot}: keine Spule zugeordnet, {wanted:0.#} g nicht abgebucht."));
                continue;
            }

            // The stock never drops below zero; that is worth a warning, not an error.
            var taken = Math.Min(wanted, spool.RemainingGrams);
            if (taken < wanted)
            {
                warnings.Add(Text($"Slot {slot.Slot}: Die Spule hatte nur {spool.RemainingGrams:0.#} g, gebraucht wurden {wanted:0.#} g."));
            }

            var reason = $"Druck {job.ProjectName}" + (share < 100 ? $" ({share} %)" : string.Empty);
            filaments.Add(spool.SetRemaining(
                spool.RemainingGrams - taken, reason.Length > 200 ? reason[..200] : reason, now, job.Id));
            slot.BookedGrams = taken;
        }

        job.Status = result;
        job.ProgressPercent = share;
        job.FinishedAtUtc = now;
        job.Warning = string.Join(" ", warnings);
        job.Version = Guid.NewGuid();
    }

    /// <summary>Gives the booked amounts back to their spools.</summary>
    public async Task RevertAsync(PrintJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (!job.IsBooked)
        {
            return;
        }

        var now = time.GetUtcNow().UtcDateTime;
        foreach (var slot in job.Slots.Where(s => s.BookedGrams > 0))
        {
            var spool = slot.SpoolId is { } id ? await filaments.FindSpoolAsync(job.OwnerId, id, cancellationToken) : null;
            if (spool is not null)
            {
                filaments.Add(spool.SetRemaining(
                    spool.RemainingGrams + slot.BookedGrams, "Druckbuchung zurückgenommen", now, job.Id));
            }

            slot.BookedGrams = 0;
        }

        job.Status = PrintJobStatus.Reverted;
        job.Warning = string.Empty;
        job.Version = Guid.NewGuid();
    }

    private static string Text(FormattableString text) => text.ToString(German);
}
