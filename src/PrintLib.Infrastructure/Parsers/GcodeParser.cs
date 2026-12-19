using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;

namespace PrintLib.Infrastructure.Parsers;

/// <summary>
/// G-code is stored as it is: no preview and no dimensions. The slicers write their results into comment lines at the
/// start and at the end of the file (OrcaSlicer, Bambu Studio, PrusaSlicer, Cura); only those are read, so that large
/// files stay quick. What a file does not say stays empty.
/// </summary>
public sealed partial class GcodeParser : IModelFileParser
{
    private const int HeadBytes = 64 * 1024;
    private const int TailBytes = 256 * 1024;
    private const int MaximumSeconds = 365 * 24 * 3600;

    public ModelFormat Format => ModelFormat.Gcode;

    public string Extension => ".gcode";

    public async Task<ModelInfo> ParseAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var length = content.Length;
        var head = new byte[(int)Math.Min(length, HeadBytes)];
        var read = await content.ReadAtLeastAsync(head, head.Length, false, cancellationToken);
        if (read == 0 || Array.IndexOf(head, (byte)0, 0, read) >= 0)
        {
            // G-code is text; a zero byte means a binary file.
            throw new InvalidModelException("gcodeInvalid", "Die G-Code-Datei ist leer oder kein Text.");
        }

        var text = new StringBuilder(Encoding.UTF8.GetString(head, 0, read));
        if (length > HeadBytes)
        {
            var tailStart = Math.Max(HeadBytes, length - TailBytes);
            var tail = new byte[length - tailStart];
            content.Position = tailStart;
            var tailRead = await content.ReadAtLeastAsync(tail, tail.Length, false, cancellationToken);
            text.Append('\n').Append(Encoding.UTF8.GetString(tail, 0, tailRead));
        }

        return Summarize(text.ToString());
    }

    public static ModelInfo Summarize(string text)
    {
        var settings = Settings(text);
        var metadata = new Dictionary<string, string>();

        if (Slicer(text) is { } slicer)
        {
            metadata["Slicer"] = slicer;
        }

        var seconds = PrintSeconds(text);
        if (seconds is > 0 and <= MaximumSeconds)
        {
            var duration = TimeSpan.FromSeconds(seconds.Value);
            metadata["Druckzeit"] = $"{(int)duration.TotalHours} h {duration.Minutes} min";
        }
        else
        {
            seconds = null;
        }

        if (FilamentGrams(text) is > 0 and var grams)
        {
            metadata["Filamentverbrauch"] = string.Create(CultureInfo.InvariantCulture, $"{grams:0.#} g");
        }

        if (Number(Layers().Match(text).Groups["v"].Value) is > 0 and var layers)
        {
            metadata["Schichten"] = ((long)layers).ToString(CultureInfo.InvariantCulture);
        }

        if (Number(Height().Match(text).Groups["v"].Value) is > 0 and var height)
        {
            metadata["Höhe (mm)"] = string.Create(CultureInfo.InvariantCulture, $"{height:0.##}");
        }

        return new ModelInfo(0, null, metadata, settings, null, seconds);
    }

    private static string? Slicer(string text)
    {
        var generated = Generated().Match(text);
        if (generated.Success)
        {
            return generated.Groups["v"].Value.Trim();
        }

        return Named().Match(text) is { Success: true } named ? $"{named.Groups["n"].Value} {named.Groups["v"].Value}" : null;
    }

    /// <summary>The estimate of the slicer, in seconds.</summary>
    private static int? PrintSeconds(string text)
    {
        foreach (var pattern in new[] { BambuTime(), NormalTime() })
        {
            if (pattern.Match(text) is { Success: true } match && Duration(match.Groups["v"].Value) is { } seconds)
            {
                return seconds;
            }
        }

        return Cura().Match(text) is { Success: true } cura
            && int.TryParse(cura.Groups["v"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                ? value
                : null;
    }

    /// <summary>"1d 2h 3m 4s", every part optional.</summary>
    private static int? Duration(string text)
    {
        var total = 0.0;
        var any = false;
        foreach (Match part in DurationPart().Matches(text))
        {
            any = true;
            var value = double.Parse(part.Groups["n"].Value, CultureInfo.InvariantCulture);
            total += part.Groups["u"].Value switch
            {
                "d" => value * 86400,
                "h" => value * 3600,
                "m" => value * 60,
                _ => value,
            };
        }

        return any && total < int.MaxValue ? (int)Math.Round(total) : null;
    }

    private static decimal? FilamentGrams(string text)
    {
        foreach (var pattern in new[] { TotalUsed(), BambuWeight(), PerFilament() })
        {
            if (pattern.Match(text) is { Success: true } match)
            {
                // One value per filament, separated by commas.
                var sum = match.Groups["v"].Value.Split(',', StringSplitOptions.TrimEntries)
                    .Select(v => decimal.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0)
                    .Sum();
                if (sum > 0)
                {
                    return sum;
                }
            }
        }

        return null;
    }

    private static PrintSettings Settings(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match line in ConfigLine().Matches(text))
        {
            // The first occurrence wins; the end of the file repeats nothing else.
            values.TryAdd(line.Groups["k"].Value, line.Groups["v"].Value.Trim().Trim('"'));
        }

        string? Of(params string[] keys) => keys.Select(k => values.GetValueOrDefault(k)).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

        double? Decimal(string? value, double minimum, double maximum) =>
            double.TryParse(First(value)?.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && number >= minimum && number <= maximum
                ? number
                : null;

        var material = Of("filament_type") is { } types
            ? string.Join("/", types.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct())
            : null;
        var printer = Of("printer_model", "printer_settings_id");
        return new PrintSettings
        {
            LayerHeightMm = Decimal(Of("layer_height"), 0.01, 5),
            InfillPercent = Decimal(Of("sparse_infill_density", "fill_density"), 0, 100) is { } infill ? (int)Math.Round(infill) : null,
            Supports = Of("enable_support", "support_material") is { } support ? support is "1" or "true" : null,
            NozzleDiameterMm = Decimal(Of("nozzle_diameter"), 0.05, 5),
            WallLoops = Decimal(Of("wall_loops", "perimeters"), 0, 100) is { } walls ? (int)walls : null,
            Material = string.IsNullOrEmpty(material) ? null : Limit(material),
            Printer = printer is null ? null : Limit(printer),
        };
    }

    private static string? First(string? value) => value?.Split([',', ';'], 2)[0].Trim();

    private static string Limit(string value) => value.Length > 100 ? value[..100] : value;

    private static double? Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    // A timeout on every pattern: the files come from outside.
    [GeneratedRegex(@"^;\s*generated (?:by|with) (?<v>[^\r\n]+?)(?: on \d.*)?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase, 1000)]
    private static partial Regex Generated();

    [GeneratedRegex(@"^;\s*(?<n>BambuStudio|OrcaSlicer|PrusaSlicer|SuperSlicer)\s+(?<v>\d[\d.]*)", RegexOptions.Multiline, 1000)]
    private static partial Regex Named();

    [GeneratedRegex(@"total estimated time:\s*(?<v>[0-9dhms ]+)", RegexOptions.None, 1000)]
    private static partial Regex BambuTime();

    [GeneratedRegex(@"^;\s*estimated printing time \(normal mode\)\s*=\s*(?<v>[0-9dhms ]+)", RegexOptions.Multiline, 1000)]
    private static partial Regex NormalTime();

    [GeneratedRegex(@"^;TIME:(?<v>\d+)", RegexOptions.Multiline, 1000)]
    private static partial Regex Cura();

    [GeneratedRegex(@"(?<n>\d+(?:\.\d+)?)\s*(?<u>[dhms])", RegexOptions.None, 1000)]
    private static partial Regex DurationPart();

    [GeneratedRegex(@"^;\s*total filament used \[g\]\s*=\s*(?<v>[\d.,\s]+)", RegexOptions.Multiline, 1000)]
    private static partial Regex TotalUsed();

    [GeneratedRegex(@"^;\s*total filament weight \[g\]\s*:\s*(?<v>[\d.,\s]+)", RegexOptions.Multiline, 1000)]
    private static partial Regex BambuWeight();

    [GeneratedRegex(@"^;\s*filament used \[g\]\s*=\s*(?<v>[\d.,\s]+)", RegexOptions.Multiline, 1000)]
    private static partial Regex PerFilament();

    [GeneratedRegex(@"^;\s*(?:total layers count\s*=|total layer number\s*:|LAYER_COUNT:)\s*(?<v>\d+)", RegexOptions.Multiline | RegexOptions.IgnoreCase, 1000)]
    private static partial Regex Layers();

    [GeneratedRegex(@"^;\s*max_z_height\s*:\s*(?<v>[\d.]+)", RegexOptions.Multiline, 1000)]
    private static partial Regex Height();

    [GeneratedRegex(@"^;\s*(?<k>[a-z_]+)\s*=\s*(?<v>[^\r\n]*)$", RegexOptions.Multiline, 1000)]
    private static partial Regex ConfigLine();
}
