using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;

namespace PrintLib.Infrastructure.Parsers;

/// <summary>
/// 3MF including the additions of Bambu Studio and OrcaSlicer: objects in separate parts (production
/// extension), Metadata/project_settings.config, Metadata/slice_info.config and plate previews.
/// The bounding box of rotated parts is computed from their boxes and can be slightly too large.
/// </summary>
public sealed class ThreeMfParser : IModelFileParser
{
    private const string DefaultModel = "3D/3dmodel.model";
    private const string ProductionNamespace = "http://schemas.microsoft.com/3dmanufacturing/production/2015/06";
    private const long MaximumModelBytes = 2L * 1024 * 1024 * 1024;
    private const int MaximumConfigBytes = 8 * 1024 * 1024;
    private const int MaximumThumbnailBytes = 2 * 1024 * 1024;
    private const int MaximumDepth = 16;
    private const int MaximumInstances = 100_000;

    private static readonly double[] Identity = [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0];

    private static readonly string[] ThumbnailCandidates =
    [
        "Auxiliaries/.thumbnails/thumbnail_3mf.png",
        "Auxiliaries/.thumbnails/thumbnail_middle.png",
        "Metadata/plate_1.png",
        "Metadata/thumbnail.png",
    ];

    public ModelFormat Format => ModelFormat.ThreeMf;

    public string Extension => ".3mf";

    // Zip and XML reading is synchronous work on a local file; it runs outside the request thread.
    public Task<ModelInfo> ParseAsync(Stream content, CancellationToken cancellationToken) =>
        Task.Run(() => Parse(content, cancellationToken), cancellationToken);

    private static ModelInfo Parse(Stream content, CancellationToken cancellationToken)
    {
        try
        {
            using var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
            var relationships = ReadRelationships(zip);
            var rootTarget = relationships.FirstOrDefault(r => r.Type.EndsWith("/3dmodel", StringComparison.Ordinal)).Target;
            var model = ReadParts(zip, Normalize(rootTarget ?? DefaultModel), cancellationToken);

            var bounds = new Bounds();
            long triangles = 0;
            var instances = 0;
            foreach (var item in model.Build)
            {
                var result = Resolve(model, item.Key, 0, ref instances);
                bounds.Add(result.Bounds, item.Transform);
                triangles += result.Triangles;
            }

            if (triangles == 0)
            {
                throw new InvalidModelException("threeMfNoModel", "Das 3MF enthält kein Modell.");
            }

            var settings = ReadProjectSettings(zip, model.Metadata);
            var printSeconds = ReadSliceInfo(zip, model.Metadata);
            return new ModelInfo(
                triangles,
                bounds.ToDimensions(model.MillimetresPerUnit),
                model.Metadata,
                settings,
                ReadThumbnail(zip, relationships),
                printSeconds);
        }
        catch (Exception exception) when (exception is InvalidDataException or XmlException or FormatException or OverflowException)
        {
            throw new InvalidModelException("threeMfBroken", "Das 3MF ist beschädigt.", null, exception);
        }
    }

    private static string Normalize(string path) => path.Replace('\\', '/').TrimStart('/');

    private static XmlReader CreateReader(Stream stream) => XmlReader.Create(
        stream,
        new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreWhitespace = true });

    private static List<(string Type, string Target)> ReadRelationships(ZipArchive zip) =>
        ReadXml(zip, "_rels/.rels")?.Root?.Elements()
            .Where(e => e.Name.LocalName == "Relationship")
            .Select(e => ((string?)e.Attribute("Type") ?? string.Empty, (string?)e.Attribute("Target") ?? string.Empty))
            .ToList() ?? [];

    /// <summary>Reads the root part and every part it refers to.</summary>
    private static Model ReadParts(ZipArchive zip, string rootPath, CancellationToken cancellationToken)
    {
        var model = new Model();
        var read = new HashSet<string>();
        model.Pending.Enqueue(rootPath);
        var budget = MaximumModelBytes;
        while (model.Pending.TryDequeue(out var path))
        {
            if (!read.Add(path))
            {
                continue;
            }

            var entry = zip.GetEntry(path) ?? throw new InvalidModelException("threeMfPartMissing", $"Der Teil '{path}' fehlt.", new { path });
            budget -= entry.Length;
            if (budget < 0)
            {
                throw new InvalidModelException("modelTooLarge", "Das Modell ist entpackt zu groß.");
            }

            ReadPart(entry, path, path == rootPath, model, cancellationToken);
        }

        return model;
    }

    private static void ReadPart(ZipArchiveEntry entry, string path, bool isRoot, Model model, CancellationToken cancellationToken)
    {
        using var stream = entry.Open();
        using var reader = CreateReader(stream);
        ModelObject? current = null;
        long nodes = 0;
        reader.Read();
        while (!reader.EOF)
        {
            if (++nodes % 10_000 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "object")
            {
                current = null;
            }

            if (reader.NodeType == XmlNodeType.Element)
            {
                switch (reader.LocalName)
                {
                    case "model" when isRoot:
                        model.MillimetresPerUnit = MillimetresPerUnit(reader.GetAttribute("unit"));
                        break;
                    case "metadata" when isRoot && current is null:
                        // Moves the reader behind the element, so there is no further Read() here.
                        ReadMetadata(reader, model.Metadata);
                        continue;
                    case "object":
                        current = new ModelObject();
                        model.Objects[(path, reader.GetAttribute("id") ?? string.Empty)] = current;
                        break;
                    case "vertex" when current is not null:
                        current.Bounds.Add(Number(reader, "x"), Number(reader, "y"), Number(reader, "z"));
                        break;
                    case "triangle" when current is not null:
                        current.Triangles++;
                        break;
                    case "component" when current is not null:
                        current.Components.Add(ReadReference(reader, path, model));
                        break;
                    case "item" when isRoot:
                        model.Build.Add(ReadReference(reader, path, model));
                        break;
                    default:
                        break;
                }
            }

            reader.Read();
        }
    }

    private static Reference ReadReference(XmlReader reader, string currentPath, Model model)
    {
        var other = reader.GetAttribute("path", ProductionNamespace);
        var path = other is null ? currentPath : Normalize(other);
        model.Pending.Enqueue(path);
        return new Reference((path, reader.GetAttribute("objectid") ?? string.Empty), Transform(reader));
    }

    private static void ReadMetadata(XmlReader reader, Dictionary<string, string> metadata)
    {
        var name = reader.GetAttribute("name");
        var value = reader.ReadElementContentAsString().Trim();
        if (name is { Length: > 0 and <= 100 } && value.Length > 0 && metadata.Count < 50)
        {
            metadata[name] = value.Length > 2000 ? value[..2000] : value;
        }
    }

    private static double MillimetresPerUnit(string? unit) => unit switch
    {
        "micron" => 0.001,
        "centimeter" => 10,
        "inch" => 25.4,
        "foot" => 304.8,
        "meter" => 1000,
        _ => 1,
    };

    private static double Number(XmlReader reader, string attribute) =>
        double.Parse(reader.GetAttribute(attribute) ?? throw new FormatException(attribute), NumberStyles.Float, CultureInfo.InvariantCulture);

    private static double[] Transform(XmlReader reader)
    {
        if (reader.GetAttribute("transform") is not { } text)
        {
            return Identity;
        }

        var values = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(v => double.Parse(v, NumberStyles.Float, CultureInfo.InvariantCulture))
            .ToArray();
        return values.Length == 12 ? values : throw new FormatException("transform");
    }

    private static (Bounds Bounds, long Triangles) Resolve(Model model, (string, string) key, int depth, ref int instances)
    {
        // The limits protect against cycles and against components that multiply each other.
        if (depth > MaximumDepth || ++instances > MaximumInstances || !model.Objects.TryGetValue(key, out var item))
        {
            throw new InvalidModelException("threeMfStructure", "Die Objektstruktur des 3MF ist ungültig.");
        }

        var bounds = item.Bounds;
        var triangles = item.Triangles;
        foreach (var component in item.Components)
        {
            var child = Resolve(model, component.Key, depth + 1, ref instances);
            bounds.Add(child.Bounds, component.Transform);
            triangles += child.Triangles;
        }

        return (bounds, triangles);
    }

    private static byte[]? ReadEntry(ZipArchive zip, string path, int maximumBytes)
    {
        if (zip.GetEntry(path) is not { } entry || entry.Length > maximumBytes)
        {
            return null;
        }

        using var stream = entry.Open();
        var buffer = new byte[entry.Length];
        stream.ReadExactly(buffer);
        return buffer;
    }

    private static XDocument? ReadXml(ZipArchive zip, string path)
    {
        if (ReadEntry(zip, path, MaximumConfigBytes) is not { } bytes)
        {
            return null;
        }

        using var reader = CreateReader(new MemoryStream(bytes));
        return XDocument.Load(reader);
    }

    /// <summary>JSON written by Bambu Studio and OrcaSlicer. Values are strings or arrays of strings.</summary>
    private static PrintSettings ReadProjectSettings(ZipArchive zip, Dictionary<string, string> metadata)
    {
        if (ReadEntry(zip, "Metadata/project_settings.config", MaximumConfigBytes) is not { } bytes)
        {
            return new PrintSettings();
        }

        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new PrintSettings();
            }

            if (Text(root, "printer_settings_id") is { } profile)
            {
                metadata["Druckerprofil"] = profile;
            }

            return new PrintSettings
            {
                LayerHeightMm = Decimal(root, "layer_height", 0.01, 5),
                InfillPercent = (int?)Decimal(root, "sparse_infill_density", 0, 100),
                Supports = Text(root, "enable_support") switch { "1" => true, "0" => false, _ => null },
                NozzleDiameterMm = Decimal(root, "nozzle_diameter", 0.05, 5),
                WallLoops = (int?)Decimal(root, "wall_loops", 0, 100),
                Material = Text(root, "filament_type"),
                Printer = Text(root, "printer_model"),
            };
        }
        catch (JsonException)
        {
            // Settings are optional; a broken file must not prevent the import.
            return new PrintSettings();
        }
    }

    private static string? Text(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            value = value.EnumerateArray().FirstOrDefault();
        }

        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return string.IsNullOrWhiteSpace(text) ? null : text.Length > 100 ? text[..100] : text;
    }

    private static double? Decimal(JsonElement root, string name, double minimum, double maximum) =>
        double.TryParse(Text(root, name)?.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
        && number >= minimum && number <= maximum
            ? number
            : null;

    /// <summary>Predictions of an already sliced project, summed over all plates.</summary>
    private static int? ReadSliceInfo(ZipArchive zip, Dictionary<string, string> metadata)
    {
        if (ReadXml(zip, "Metadata/slice_info.config")?.Root is not { } root)
        {
            return null;
        }

        int? printSeconds = null;
        if (Sum(root, "prediction") is > 0 and < 100_000_000 and var seconds)
        {
            var duration = TimeSpan.FromSeconds(seconds);
            metadata["Geschätzte Druckzeit"] = $"{(int)duration.TotalHours} h {duration.Minutes} min";
            printSeconds = (int)seconds;
        }

        if (Sum(root, "weight") is > 0 and var grams)
        {
            metadata["Geschätztes Gewicht"] = string.Create(CultureInfo.InvariantCulture, $"{grams:0.#} g");
        }

        return printSeconds;
    }

    private static double Sum(XElement root, string key) => root.Elements("plate")
        .SelectMany(p => p.Elements("metadata"))
        .Where(m => (string?)m.Attribute("key") == key)
        .Sum(m => double.TryParse((string?)m.Attribute("value"), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0);

    private static byte[]? ReadThumbnail(ZipArchive zip, List<(string Type, string Target)> relationships) =>
        relationships.Where(r => r.Type.EndsWith("/thumbnail", StringComparison.Ordinal))
            .Select(r => Normalize(r.Target))
            .Concat(ThumbnailCandidates)
            .Where(path => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .Select(path => ReadEntry(zip, path, MaximumThumbnailBytes))
            .FirstOrDefault(bytes => bytes is not null);

    private sealed record Reference((string, string) Key, double[] Transform);

    private sealed class Model
    {
        public Queue<string> Pending { get; } = new();

        public Dictionary<(string, string), ModelObject> Objects { get; } = [];

        public List<Reference> Build { get; } = [];

        public Dictionary<string, string> Metadata { get; } = [];

        public double MillimetresPerUnit { get; set; } = 1;
    }

    private sealed class ModelObject
    {
        public Bounds Bounds;

        public long Triangles { get; set; }

        public List<Reference> Components { get; } = [];
    }
}
