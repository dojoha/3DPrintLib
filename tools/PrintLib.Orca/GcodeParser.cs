using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace PrintLib.Orca;

/// <summary>Consumption of one filament slot, counted from 1.</summary>
public sealed record FilamentUse(int Slot, decimal? Grams, decimal? Millimetres);

public sealed record GcodeSummary(IReadOnlyList<FilamentUse> Filaments, int? PrintTimeSeconds);

/// <summary>
/// Reads the comment lines of Orca Slicer. Two spellings exist: the PrusaSlicer style
/// ("; filament used [g] = 1.2, 3.4") and the header for Bambu printers ("; total filament weight [g] : 1.2,3.4").
/// Missing lines simply give no value.
/// </summary>
public static partial class GcodeParser
{
    /// <summary>A G-code file, or a sliced project that contains one G-code per plate.</summary>
    public static GcodeSummary ParseFile(string path)
    {
        if (!path.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase))
        {
            return Parse(File.ReadLines(path));
        }

        using var zip = ZipFile.OpenRead(path);
        var plates = zip.Entries
            .Where(e => e.FullName.EndsWith(".gcode", StringComparison.OrdinalIgnoreCase))
            .Select(e =>
            {
                using var reader = new StreamReader(e.Open());
                return Parse(Lines(reader));
            })
            .ToList();
        return Sum(plates);
    }

    public static GcodeSummary Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        List<decimal?>? grams = null, millimetres = null, headerGrams = null, headerMillimetres = null;
        List<int>? headerSlots = null;
        int? seconds = null, headerSeconds = null;

        foreach (var line in lines)
        {
            // The values stand in comments; skipping the moves keeps large files quick.
            if (line.Length == 0 || line[0] != ';')
            {
                continue;
            }

            if (Footer().Match(line) is { Success: true } footer)
            {
                var values = Numbers(footer.Groups["values"].Value);
                if (footer.Groups["unit"].Value == "g")
                {
                    grams = values;
                }
                else if (footer.Groups["unit"].Value == "mm")
                {
                    millimetres = values;
                }
            }
            else if (Header().Match(line) is { Success: true } header)
            {
                var values = Numbers(header.Groups["values"].Value);
                if (header.Groups["unit"].Value == "g")
                {
                    headerGrams = values;
                }
                else
                {
                    headerMillimetres = values;
                }
            }
            else if (HeaderSlots().Match(line) is { Success: true } slots)
            {
                headerSlots = [.. Numbers(slots.Groups["values"].Value).Select(v => (int)(v ?? 0))];
            }
            else if (EstimatedTime().Match(line) is { Success: true } time)
            {
                seconds = Seconds(time.Groups["time"].Value);
            }
            else if (TotalTime().Match(line) is { Success: true } total)
            {
                headerSeconds = Seconds(total.Groups["time"].Value);
            }
        }

        // The footer lists every slot; the header may list only the used ones and then names them.
        var fromFooter = grams is not null || millimetres is not null;
        var weight = fromFooter ? grams : headerGrams;
        var length = fromFooter ? millimetres : headerMillimetres;
        var count = Math.Max(weight?.Count ?? 0, length?.Count ?? 0);
        var numbered = !fromFooter && headerSlots?.Count == count;

        var filaments = Enumerable.Range(0, count)
            .Select(i => new FilamentUse(
                numbered ? headerSlots![i] : i + 1, weight?.ElementAtOrDefault(i), length?.ElementAtOrDefault(i)))
            .Where(f => f.Slot > 0 && (f.Grams > 0 || f.Millimetres > 0))
            .ToList();
        return new GcodeSummary(filaments, seconds ?? headerSeconds);
    }

    /// <summary>All plates of a project are one job.</summary>
    private static GcodeSummary Sum(List<GcodeSummary> plates) => new(
        [.. plates.SelectMany(p => p.Filaments)
            .GroupBy(f => f.Slot)
            .OrderBy(g => g.Key)
            .Select(g => new FilamentUse(g.Key, g.Sum(f => f.Grams), g.Sum(f => f.Millimetres)))],
        plates.Any(p => p.PrintTimeSeconds is not null) ? plates.Sum(p => p.PrintTimeSeconds ?? 0) : null);

    private static IEnumerable<string> Lines(StreamReader reader)
    {
        while (reader.ReadLine() is { } line)
        {
            yield return line;
        }
    }

    private static List<decimal?> Numbers(string text) =>
        [.. text.Split([',', ';'], StringSplitOptions.TrimEntries)
            .Select(part => decimal.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value >= 0
                ? value
                : (decimal?)null)];

    /// <summary>"1d 2h 3m 4s" in any combination.</summary>
    private static int? Seconds(string text)
    {
        var total = 0L;
        var found = false;
        foreach (Match part in TimePart().Matches(text))
        {
            found = true;
            total += long.Parse(part.Groups[1].Value, CultureInfo.InvariantCulture) * part.Groups[2].Value switch
            {
                "d" => 86_400,
                "h" => 3_600,
                "m" => 60,
                _ => 1,
            };
        }

        return found && total <= int.MaxValue ? (int)total : null;
    }

    // "total filament used [g]" is the sum and deliberately not matched.
    [GeneratedRegex(@"^;\s*filament used \[(?<unit>g|mm|cm3)\]\s*=\s*(?<values>.*)$")]
    private static partial Regex Footer();

    [GeneratedRegex(@"^;\s*total filament (?:weight|length) \[(?<unit>g|mm)\]\s*:\s*(?<values>.*)$")]
    private static partial Regex Header();

    [GeneratedRegex(@"^;\s*filament:\s*(?<values>[\d,\s]+)$")]
    private static partial Regex HeaderSlots();

    [GeneratedRegex(@"^;\s*estimated printing time \(normal mode\)\s*=\s*(?<time>.+)$")]
    private static partial Regex EstimatedTime();

    [GeneratedRegex(@"total estimated time:\s*(?<time>[\ddhms ]+)")]
    private static partial Regex TotalTime();

    [GeneratedRegex(@"(\d{1,9})\s*([dhms])")]
    private static partial Regex TimePart();
}
