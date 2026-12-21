using PrintLib.Application.Filaments;
using PrintLib.Domain.Filaments;
using PrintLib.Domain.Printing;

namespace PrintLib.Application.Printing;

/// <summary>
/// The only place that moves filament between the spools and the prints. Every booking is given back in the
/// same amount (<see cref="PrintUsage.BookedGrams"/>), so that changing or deleting a print leaves the spool right.
/// The caller saves.
/// </summary>
public sealed class UsageBooker(IFilamentRepository filaments, TimeProvider time)
{
    /// <summary>Squared distance in RGB up to which two colours count as the same filament (about 90 per channel step).</summary>
    private const int MaximumColourDistance = 90 * 90;

    public async Task BookAsync(PrintJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        var now = time.GetUtcNow().UtcDateTime;
        foreach (var line in job.Usage)
        {
            var wanted = job.TotalGrams(line);
            var spool = line.SpoolId is { } id ? await filaments.FindSpoolAsync(job.OwnerId, id, cancellationToken) : null;
            line.BookedGrams = 0;
            line.Cost = PriceOf(spool, wanted) ?? (line.PerCopyCost is { } cost
                ? Math.Round((cost * job.Copies * (1 + (job.WastePercent / 100))) + (line.ExtraGrams > 0 && line.PerCopyGrams > 0 ? cost / line.PerCopyGrams * line.ExtraGrams : 0), 2)
                : null);
            if (spool is null || wanted <= 0)
            {
                continue;
            }

            // The stock does not drop below zero.
            var taken = Math.Min(wanted, spool.RemainingGrams);
            filaments.Add(spool.SetRemaining(spool.RemainingGrams - taken, Reason($"Druck {job.ProjectName}"), now, job.Id));
            line.BookedGrams = taken;
        }
    }

    /// <summary>Gives the booked grams back to their spools.</summary>
    public async Task RevertAsync(PrintJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        var now = time.GetUtcNow().UtcDateTime;
        foreach (var line in job.Usage.Where(l => l.BookedGrams > 0))
        {
            var spool = line.SpoolId is { } id ? await filaments.FindSpoolAsync(job.OwnerId, id, cancellationToken) : null;
            if (spool is not null)
            {
                filaments.Add(spool.SetRemaining(
                    spool.RemainingGrams + line.BookedGrams, Reason($"Druckbuchung zurückgenommen: {job.ProjectName}"), now, job.Id));
            }

            line.BookedGrams = 0;
            line.Cost = null;
        }
    }

    /// <summary>
    /// Same material and a colour that is near enough; opened spools (least left) first. Without such a spool there is
    /// no suggestion: booking another colour would charge the wrong spool.
    /// </summary>
    public static Spool? Suggest(IReadOnlyList<Filament> stock, string material, string colorHex)
    {
        ArgumentNullException.ThrowIfNull(stock);
        var known = IsColour(colorHex);
        return stock.Where(f => string.Equals(f.Material, material, StringComparison.OrdinalIgnoreCase)
                && f.Spools.Any(s => s.RemainingGrams > 0)
                && (!known || Distance(f.ColorHex, colorHex) <= MaximumColourDistance))
            .OrderBy(f => Distance(f.ColorHex, colorHex))
            .FirstOrDefault()?
            .Spools.Where(s => s.RemainingGrams > 0)
            .OrderBy(s => s.RemainingGrams)
            .First();
    }

    private static decimal? PriceOf(Spool? spool, decimal grams) =>
        spool?.PricePerKilogram is { } perKilogram ? Math.Round(perKilogram * grams / 1000, 2, MidpointRounding.AwayFromZero) : null;

    private static string Reason(string text) => text.Length > 200 ? text[..200] : text;

    private static bool IsColour(string hex) => hex.Length >= 7 && hex[0] == '#' && hex[1..7].All(char.IsAsciiHexDigit);

    private static int Distance(string first, string second)
    {
        static int[] Parts(string hex) => IsColour(hex)
            ? [Convert.ToInt32(hex.Substring(1, 2), 16), Convert.ToInt32(hex.Substring(3, 2), 16), Convert.ToInt32(hex.Substring(5, 2), 16)]
            : [128, 128, 128];

        return Parts(first).Zip(Parts(second), (a, b) => (a - b) * (a - b)).Sum();
    }
}
