using PrintLib.Domain.Printing;

namespace PrintLib.Application.Printing;

public sealed record UsageTotal(decimal Grams, decimal Cost, int Prints);

public sealed record UsageByFile(Guid? FileId, string Name, decimal Grams, decimal Cost, int Prints);

public sealed record UsageBySpool(Guid? SpoolId, string Material, string ColorHex, decimal Grams, decimal Cost);

public sealed record UsageByMonth(string Month, decimal Grams, decimal Cost, int Prints);

/// <summary>What was used in a period: per model, per spool and per month.</summary>
public sealed record UsageReport(
    UsageTotal Total,
    IReadOnlyList<UsageByFile> Files,
    IReadOnlyList<UsageBySpool> Spools,
    IReadOnlyList<UsageByMonth> Months)
{
    internal static UsageReport Of(IReadOnlyList<PrintJob> jobs)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        var rows = jobs.SelectMany(j => j.Usage.Select(u => (Job: j, Line: u, Grams: j.TotalGrams(u), Cost: u.Cost ?? 0m))).ToList();
        return new UsageReport(
            new UsageTotal(rows.Sum(r => r.Grams), rows.Sum(r => r.Cost), jobs.Count),
            [.. jobs.GroupBy(j => (j.FileId, Name: j.FileId is null ? j.ProjectName : string.Empty))
                .Select(g => new UsageByFile(
                    g.Key.FileId,
                    g.Key.FileId is null ? g.Key.Name : g.First().ProjectName,
                    g.Sum(j => j.Usage.Sum(j.TotalGrams)),
                    g.Sum(j => j.Usage.Sum(u => u.Cost ?? 0m)),
                    g.Count()))
                .OrderByDescending(f => f.Grams)],
            [.. rows.GroupBy(r => (r.Line.SpoolId, r.Line.Material, r.Line.ColorHex))
                .Select(g => new UsageBySpool(g.Key.SpoolId, g.Key.Material, g.Key.ColorHex, g.Sum(r => r.Grams), g.Sum(r => r.Cost)))
                .OrderByDescending(s => s.Grams)],
            [.. jobs.GroupBy(j => (j.FinishedAtUtc ?? j.CreatedAtUtc).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture))
                .Select(g => new UsageByMonth(
                    g.Key,
                    g.Sum(j => j.Usage.Sum(j.TotalGrams)),
                    g.Sum(j => j.Usage.Sum(u => u.Cost ?? 0m)),
                    g.Count()))
                .OrderBy(m => m.Month, StringComparer.Ordinal)]);
    }
}
