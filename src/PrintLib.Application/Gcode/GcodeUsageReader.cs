using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace PrintLib.Application.Gcode;

/// <summary>
/// Reads the filament consumption from G-code of OrcaSlicer, in a stream and without keeping the file in memory.
/// Two sources: the totals the slicer writes as comments (primary) and a count of the extrusion moves
/// (check and fallback). Retractions are paid back first, so a push after a retraction is no consumption. The
/// block "Custom" and everything before the first feature (start routine, prime line) is counted separately.
/// </summary>
public static partial class GcodeUsageReader
{
    /// <summary>Above this difference between footer and count the result is flagged.</summary>
    public const decimal DeviationPercent = 2m;

    private const int MaximumFilaments = 16;
    private static readonly string[] PrimeFeatures = ["Custom", "start"];

    /// <summary>A G-code file, or a sliced project (.gcode.3mf, a ZIP with G-code per plate; the first plate is read).</summary>
    public static GcodeUsageReport Read(Stream content, string fileName)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(fileName);
        if (!fileName.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase))
        {
            using var reader = new StreamReader(content);
            return Read(reader);
        }

        using var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
        var entry = zip.Entries
            .Where(e => e.FullName.EndsWith(".gcode", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.FullName, StringComparer.Ordinal)
            .FirstOrDefault()
            ?? throw new InvalidDataException("The project contains no G-code.");
        using var entryReader = new StreamReader(entry.Open());
        return Read(entryReader);
    }

    public static GcodeUsageReport Read(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var lengths = new SortedDictionary<int, SortedDictionary<string, decimal>>();
        var pending = new decimal[MaximumFilaments];
        var relative = true;
        var position = 0m;
        var tool = 0;
        var feature = "start";

        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0)
            {
                continue;
            }

            if (line[0] == ';')
            {
                if (line.StartsWith("; FEATURE:", StringComparison.Ordinal))
                {
                    feature = line[10..].Trim();
                }
                else
                {
                    Remember(line, values);
                }

                continue;
            }

            var code = line.AsSpan();
            var comment = code.IndexOf(';');
            if (comment >= 0)
            {
                code = code[..comment];
            }

            code = code.Trim();
            if (code.IsEmpty)
            {
                continue;
            }

            if (code[0] == 'T' && int.TryParse(code[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var next))
            {
                // T255 and the like are no filaments.
                tool = next < MaximumFilaments ? next : tool;
                continue;
            }

            if (code.StartsWith("M82"))
            {
                relative = false;
            }
            else if (code.StartsWith("M83"))
            {
                relative = true;
            }
            else if (code.StartsWith("G92"))
            {
                if (Extruder(code) is { } set)
                {
                    position = set;
                }
            }
            else if (IsMove(code) && Extruder(code) is { } e)
            {
                var delta = relative ? e : e - position;
                if (!relative)
                {
                    position = e;
                }

                if (delta < 0)
                {
                    pending[tool] -= delta;
                    continue;
                }

                var pay = Math.Min(delta, pending[tool]);
                pending[tool] -= pay;
                if (delta - pay > 0)
                {
                    var perFeature = lengths.TryGetValue(tool, out var known) ? known : lengths[tool] = new(StringComparer.Ordinal);
                    perFeature[feature] = perFeature.GetValueOrDefault(feature) + delta - pay;
                }
            }
        }

        return Build(values, lengths);
    }

    private static GcodeUsageReport Build(Dictionary<string, string> values, SortedDictionary<int, SortedDictionary<string, decimal>> lengths)
    {
        var types = List(values, "filament_type");
        var colours = List(values, "filament_colour");
        var densities = Numbers(values, "filament_density");
        var diameters = Numbers(values, "filament_diameter");
        var costs = Numbers(values, "filament cost", "filament_cost");
        var mm = Numbers(values, "filament used [mm]", "total filament length [mm]");
        var cm3 = Numbers(values, "filament used [cm3]", "total filament volume [cm^3]");
        var grams = Numbers(values, "filament used [g]", "total filament weight [g]");

        var count = new[] { types.Count, colours.Count, mm.Count, grams.Count, lengths.Count == 0 ? 0 : lengths.Keys.Max() + 1 }.Max();
        var filaments = new List<FilamentUsage>();
        for (var i = 0; i < count && i < MaximumFilaments; i++)
        {
            var features = lengths.TryGetValue(i, out var found) ? found : [];
            var total = features.Values.Sum();
            var prime = PrimeFeatures.Sum(name => features.GetValueOrDefault(name));
            filaments.Add(new FilamentUsage(
                i + 1,
                i < types.Count ? types[i] : string.Empty,
                i < colours.Count ? colours[i] : string.Empty,
                At(densities, i),
                At(diameters, i),
                At(mm, i),
                At(cm3, i),
                At(grams, i),
                At(costs, i),
                total - prime,
                total,
                features.ToDictionary(f => f.Key, f => f.Value, StringComparer.Ordinal)));
        }

        // Filaments that neither the slicer nor the moves used are no part of the print (e.g. unused AMS slots).
        filaments = [.. filaments.Where(f => f.FooterMillimetres is > 0 || f.FooterGrams is > 0 || f.ComputedMillimetresWithPrime > 0)];
        return new GcodeUsageReport(filaments, Seconds(values), Layer(values), mm.Count > 0 || grams.Count > 0);
    }

    private static decimal? At(List<decimal> list, int index) => index < list.Count ? list[index] : null;

    private static bool IsMove(ReadOnlySpan<char> code) =>
        code.Length > 2 && code[0] == 'G' && code[1] is >= '0' and <= '3' && (code.Length == 2 || !char.IsDigit(code[2]));

    /// <summary>The value after the letter E in a line of G-code.</summary>
    private static decimal? Extruder(ReadOnlySpan<char> code)
    {
        for (var i = 1; i < code.Length; i++)
        {
            if (code[i] == 'E' && code[i - 1] == ' ')
            {
                var end = code[i..].IndexOf(' ');
                var token = end < 0 ? code[(i + 1)..] : code[(i + 1)..(i + end)];
                return decimal.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
            }
        }

        return null;
    }

    private static void Remember(string line, Dictionary<string, string> values)
    {
        // "; key = value" (footer, config) or "; key: value" (header).
        if (line.Length < 5 || line[1] != ' ' || line.Length > 2000)
        {
            return;
        }

        var equals = line.IndexOf(" = ", StringComparison.Ordinal);
        var colon = line.IndexOf(" : ", StringComparison.Ordinal);
        if (colon < 0)
        {
            colon = line.IndexOf(": ", StringComparison.Ordinal);
        }

        var split = equals >= 0 && (colon < 0 || equals < colon) ? equals : colon;
        if (split < 0)
        {
            return;
        }

        var key = line[2..split].Trim();
        if (Wanted(key))
        {
            // The last occurrence wins; the footer comes after the header.
            values[key] = line[split..].TrimStart(' ', '=', ':').Trim();
        }
    }

    private static bool Wanted(string key) => key switch
    {
        "filament_type" or "filament_colour" or "filament_density" or "filament_diameter" or "filament_cost" => true,
        "filament cost" or "filament used [mm]" or "filament used [cm3]" or "filament used [g]" => true,
        "total filament length [mm]" or "total filament volume [cm^3]" or "total filament weight [g]" => true,
        "total layer number" or "total estimated time" or "estimated printing time (normal mode)" => true,
        _ => false,
    };

    private static List<string> List(Dictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var text) ? [.. text.Split([';', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(Unquote)] : [];

    private static string Unquote(string text) => text.Trim('"');

    private static List<decimal> Numbers(Dictionary<string, string> values, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (values.TryGetValue(key, out var text))
            {
                return [.. text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries)
                    .Select(part => decimal.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : 0)];
            }
        }

        return [];
    }

    private static int? Layer(Dictionary<string, string> values) =>
        values.TryGetValue("total layer number", out var text) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var layers) && layers > 0
            ? layers
            : null;

    /// <summary>"1d 2h 3m 4s" or "2h 3m 4s".</summary>
    private static int? Seconds(Dictionary<string, string> values)
    {
        var text = values.GetValueOrDefault("total estimated time") ?? values.GetValueOrDefault("estimated printing time (normal mode)");
        if (text is null)
        {
            return null;
        }

        long seconds = 0;
        var any = false;
        foreach (Match part in Duration().Matches(text))
        {
            any = true;
            var amount = long.Parse(part.Groups["n"].Value, CultureInfo.InvariantCulture);
            seconds += part.Groups["u"].Value switch { "d" => amount * 86400, "h" => amount * 3600, "m" => amount * 60, _ => amount };
        }

        return any && seconds is > 0 and < 365L * 24 * 3600 ? (int)seconds : null;
    }

    [GeneratedRegex(@"(?<n>\d{1,6})(?<u>[dhms])", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Duration();
}
