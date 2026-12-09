using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using System.Xml;
using PrintLib.Application.Library;

namespace PrintLib.Infrastructure.Rendering;

internal delegate void TriangleVisitor(Vector3 a, Vector3 b, Vector3 c);

/// <summary>The triangles of a model. They can be visited more than once.</summary>
internal interface IMesh
{
    void Visit(TriangleVisitor visitor, CancellationToken cancellationToken);
}

/// <summary>Reads the triangles directly from the file in memory, without a copy of them.</summary>
internal sealed class StlMesh(MemoryStream content) : IMesh
{
    private const int HeaderLength = 84;
    private const int TriangleLength = 50;

    public void Visit(TriangleVisitor visitor, CancellationToken cancellationToken)
    {
        var data = content.GetBuffer().AsSpan(0, (int)content.Length);
        var declared = data.Length >= HeaderLength ? BinaryPrimitives.ReadUInt32LittleEndian(data[80..]) : 0;
        var expected = HeaderLength + ((long)declared * TriangleLength);
        var text = Encoding.ASCII.GetString(data[..Math.Min(data.Length, HeaderLength)]).TrimStart();
        var ascii = text.StartsWith("solid", StringComparison.Ordinal);

        if (declared > 0 && (data.Length == expected || (!ascii && data.Length > expected)))
        {
            for (var i = 0; i < declared; i++)
            {
                if ((i & 0xFFFF) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var triangle = data.Slice(HeaderLength + (i * TriangleLength) + 12, 36);
                visitor(Point(triangle), Point(triangle[12..]), Point(triangle[24..]));
            }
        }
        else if (ascii)
        {
            VisitAscii(visitor, cancellationToken);
        }
        else
        {
            throw new InvalidModelException("stlInvalid", "Keine gültige STL-Datei.");
        }
    }

    private static Vector3 Point(ReadOnlySpan<byte> data) => new(
        BinaryPrimitives.ReadSingleLittleEndian(data),
        BinaryPrimitives.ReadSingleLittleEndian(data[4..]),
        BinaryPrimitives.ReadSingleLittleEndian(data[8..]));

    private void VisitAscii(TriangleVisitor visitor, CancellationToken cancellationToken)
    {
        content.Position = 0;
        using var reader = new StreamReader(content, Encoding.ASCII, false, 65536, leaveOpen: true);
        var corners = new Vector3[3];
        var count = 0;
        while (reader.ReadLine() is { } line)
        {
            if (line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is not ["vertex", var x, var y, var z])
            {
                continue;
            }

            corners[count++] = new Vector3(Number(x), Number(y), Number(z));
            if (count == 3)
            {
                cancellationToken.ThrowIfCancellationRequested();
                visitor(corners[0], corners[1], corners[2]);
                count = 0;
            }
        }
    }

    private static float Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidModelException("notANumber", $"'{text}' ist keine Zahl.", new { text });
}

/// <summary>The build of a 3MF with all objects, components and transforms.</summary>
internal sealed class ThreeMfMesh : IMesh
{
    private const string ProductionNamespace = "http://schemas.microsoft.com/3dmanufacturing/production/2015/06";
    private const long MaximumModelBytes = 2L * 1024 * 1024 * 1024;
    private const int MaximumDepth = 16;
    private const int MaximumInstances = 100_000;

    private readonly Dictionary<(string, string), Part> _objects = [];
    private readonly List<Reference> _build = [];

    public ThreeMfMesh(Stream content, CancellationToken cancellationToken)
    {
        try
        {
            Load(content, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidDataException or XmlException or FormatException or OverflowException)
        {
            throw new InvalidModelException("threeMfBroken", "Das 3MF ist beschädigt.", null, exception);
        }
    }

    public void Visit(TriangleVisitor visitor, CancellationToken cancellationToken)
    {
        var instances = 0;
        foreach (var item in _build)
        {
            Visit(item, Matrix4x4.Identity, visitor, 0, ref instances, cancellationToken);
        }
    }

    private void Visit(
        Reference reference, Matrix4x4 parent, TriangleVisitor visitor, int depth, ref int instances,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (depth > MaximumDepth || ++instances > MaximumInstances || !_objects.TryGetValue(reference.Key, out var part))
        {
            throw new InvalidModelException("threeMfStructure", "Die Objektstruktur des 3MF ist ungültig.");
        }

        // Row vectors: first the own transform, then that of the parents.
        var transform = reference.Transform * parent;
        var indices = part.Indices;
        for (var i = 0; i + 2 < indices.Count; i += 3)
        {
            var (a, b, c) = (indices[i], indices[i + 1], indices[i + 2]);
            var count = (uint)part.Vertices.Count;
            if ((uint)a >= count || (uint)b >= count || (uint)c >= count)
            {
                throw new InvalidModelException("threeMfPoints", "Das 3MF verweist auf fehlende Punkte.");
            }

            visitor(
                Vector3.Transform(part.Vertices[a], transform),
                Vector3.Transform(part.Vertices[b], transform),
                Vector3.Transform(part.Vertices[c], transform));
        }

        foreach (var component in part.Components)
        {
            Visit(component, transform, visitor, depth + 1, ref instances, cancellationToken);
        }
    }

    private void Load(Stream content, CancellationToken cancellationToken)
    {
        using var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
        var root = zip.GetEntry("3D/3dmodel.model")?.FullName
            ?? zip.Entries.FirstOrDefault(e => e.FullName.EndsWith(".model", StringComparison.OrdinalIgnoreCase))?.FullName
            ?? throw new InvalidModelException("threeMfNoModel", "Das 3MF enthält kein Modell.");

        var pending = new Queue<string>([root]);
        var read = new HashSet<string>();
        var budget = MaximumModelBytes;
        while (pending.TryDequeue(out var path))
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

            ReadPart(entry, path, path == root, pending, cancellationToken);
        }
    }

    private void ReadPart(
        ZipArchiveEntry entry, string path, bool isRoot, Queue<string> pending, CancellationToken cancellationToken)
    {
        using var stream = entry.Open();
        using var reader = XmlReader.Create(
            stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreWhitespace = true });
        Part? current = null;
        long nodes = 0;
        while (reader.Read())
        {
            if (++nodes % 10_000 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "object")
            {
                current = null;
            }

            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            switch (reader.LocalName)
            {
                case "object":
                    current = new Part();
                    _objects[(path, reader.GetAttribute("id") ?? string.Empty)] = current;
                    break;
                case "vertex" when current is not null:
                    current.Vertices.Add(new Vector3(Value(reader, "x"), Value(reader, "y"), Value(reader, "z")));
                    break;
                case "triangle" when current is not null:
                    current.Indices.Add(Index(reader, "v1"));
                    current.Indices.Add(Index(reader, "v2"));
                    current.Indices.Add(Index(reader, "v3"));
                    break;
                case "component" when current is not null:
                    current.Components.Add(ReadReference(reader, path, pending));
                    break;
                case "item" when isRoot:
                    _build.Add(ReadReference(reader, path, pending));
                    break;
                default:
                    break;
            }
        }
    }

    private static Reference ReadReference(XmlReader reader, string currentPath, Queue<string> pending)
    {
        var other = reader.GetAttribute("path", ProductionNamespace);
        var path = other is null ? currentPath : other.Replace('\\', '/').TrimStart('/');
        pending.Enqueue(path);
        return new Reference((path, reader.GetAttribute("objectid") ?? string.Empty), Transform(reader.GetAttribute("transform")));
    }

    private static string Required(XmlReader reader, string attribute) =>
        reader.GetAttribute(attribute) ?? throw new FormatException(attribute);

    private static float Value(XmlReader reader, string attribute) =>
        float.Parse(Required(reader, attribute), NumberStyles.Float, CultureInfo.InvariantCulture);

    private static int Index(XmlReader reader, string attribute) =>
        int.Parse(Required(reader, attribute), NumberStyles.Integer, CultureInfo.InvariantCulture);

    private static Matrix4x4 Transform(string? text)
    {
        if (text is null)
        {
            return Matrix4x4.Identity;
        }

        var m = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(v => float.Parse(v, NumberStyles.Float, CultureInfo.InvariantCulture))
            .ToArray();
        return m.Length == 12
            ? new Matrix4x4(m[0], m[1], m[2], 0, m[3], m[4], m[5], 0, m[6], m[7], m[8], 0, m[9], m[10], m[11], 1)
            : throw new FormatException("transform");
    }

    private sealed record Reference((string, string) Key, Matrix4x4 Transform);

    private sealed class Part
    {
        public List<Vector3> Vertices { get; } = [];

        public List<int> Indices { get; } = [];

        public List<Reference> Components { get; } = [];
    }
}
