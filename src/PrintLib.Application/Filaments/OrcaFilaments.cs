using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PrintLib.Domain.Filaments;

namespace PrintLib.Application.Filaments;

/// <summary>A filament preset of OrcaSlicer, reduced to what the PrintLib knows.</summary>
public sealed record OrcaPreset(string Name, string Material, string Vendor, string? ColorHex);

public sealed record OrcaImportResult(int Created, int Skipped, IReadOnlyList<string> Failed);

/// <summary>Reads and writes the filament presets of OrcaSlicer (File → Export → Export Preset Bundle, or Import Configs).</summary>
public static class OrcaFilaments
{
    private const string Version = "2.8.0.16";

    private static readonly Dictionary<string, string> Densities = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PLA"] = "1.24",
        ["PETG"] = "1.27",
        ["ABS"] = "1.04",
        ["ASA"] = "1.07",
        ["TPU"] = "1.21",
        ["PA"] = "1.14",
        ["PC"] = "1.20",
        ["PVA"] = "1.23",
        ["HIPS"] = "1.04",
        ["PP"] = "0.90",
    };

    /// <summary>Null if the text is no filament preset.</summary>
    public static OrcaPreset? Parse(string json)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }

        if (root is not JsonObject preset)
        {
            return null;
        }

        var name = First(preset, "name");
        var material = First(preset, "filament_type");
        if (name.Length == 0 || material.Length == 0)
        {
            return null;
        }

        var colour = First(preset, "default_filament_colour");
        return new OrcaPreset(
            name.Length > 50 ? name[..50] : name,
            material.Length > 50 ? material[..50] : material,
            First(preset, "filament_vendor"),
            colour.Length == 7 && colour[0] == '#' && int.TryParse(colour.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _)
                ? colour.ToLowerInvariant()
                : null);
    }

    /// <summary>The preset of a filament; vendor, temperatures, diameter and price come from its first spool.</summary>
    public static (string FileName, string Json) Export(Filament filament)
    {
        ArgumentNullException.ThrowIfNull(filament);
        var spool = filament.Spools.OrderBy(s => s.CreatedAtUtc).FirstOrDefault();
        var vendor = spool?.Manufacturer is { Length: > 0 } maker ? maker : "Generic";
        var name = $"{(vendor == "Generic" ? string.Empty : vendor + " ")}{filament.Material} {filament.ColorName}".Trim();
        var nozzle = spool?.NozzleTemperature ?? 220;
        var bed = spool?.BedTemperature ?? 60;
        var density = Densities.GetValueOrDefault(filament.Material, "1.24");
        var cost = spool?.PricePerKilogram is { } perKilogram ? Math.Round(perKilogram, 2) : 0m;

        var preset = new JsonObject
        {
            ["name"] = name,
            ["from"] = "User",
            ["inherits"] = string.Empty,
            ["version"] = Version,
            ["filament_settings_id"] = Array(name),
            ["filament_type"] = Array(filament.Material),
            ["filament_vendor"] = Array(vendor),
            ["default_filament_colour"] = Array(filament.ColorHex),
            ["filament_density"] = Array(density),
            ["filament_diameter"] = Array((spool?.DiameterMm ?? 1.75m).ToString("0.##", CultureInfo.InvariantCulture)),
            ["filament_cost"] = Array(cost.ToString("0.##", CultureInfo.InvariantCulture)),
            ["nozzle_temperature"] = Array(nozzle),
            ["nozzle_temperature_initial_layer"] = Array(nozzle),
            ["hot_plate_temp"] = Array(bed),
            ["hot_plate_temp_initial_layer"] = Array(bed),
            ["textured_plate_temp"] = Array(bed),
            ["textured_plate_temp_initial_layer"] = Array(bed),
            ["compatible_printers"] = new JsonArray(),
            ["compatible_printers_condition"] = string.Empty,
        };
        var file = string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ' ' ? c : '_')).Trim() + ".json";
        return (file, preset.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>One archive with a preset per filament.</summary>
    public static byte[] ExportAll(IEnumerable<Filament> filaments)
    {
        ArgumentNullException.ThrowIfNull(filaments);
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var filament in filaments)
            {
                var (file, json) = Export(filament);
                var unique = file;
                for (var n = 2; !used.Add(unique); n++)
                {
                    unique = $"{Path.GetFileNameWithoutExtension(file)} ({n}).json";
                }

                using var writer = new StreamWriter(zip.CreateEntry(unique).Open(), new UTF8Encoding(false));
                writer.Write(json);
            }
        }

        return buffer.ToArray();
    }

    /// <summary>The presets of an archive exported by OrcaSlicer: every .json of it that is a filament preset.</summary>
    public static IReadOnlyList<string> ReadArchive(byte[] archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        const int maximumEntries = 1000;
        const int maximumEntryBytes = 1024 * 1024;
        var presets = new List<string>();
        try
        {
            using var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read);
            foreach (var entry in zip.Entries.Take(maximumEntries))
            {
                if (!entry.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                    || entry.Length is 0 or > maximumEntryBytes)
                {
                    continue;
                }

                using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
                var text = reader.ReadToEnd();
                if (Parse(text) is not null)
                {
                    presets.Add(text);
                }
            }
        }
        catch (InvalidDataException)
        {
            // Not an archive: nothing to read.
        }

        return presets;
    }

    private static JsonArray Array(object value) => new(JsonValue.Create(Convert.ToString(value, CultureInfo.InvariantCulture)));

    private static string First(JsonObject preset, string key) => preset[key] switch
    {
        JsonArray { Count: > 0 } list => list[0]?.ToString().Trim() ?? string.Empty,
        JsonValue value => value.ToString().Trim(),
        _ => string.Empty,
    };
}
