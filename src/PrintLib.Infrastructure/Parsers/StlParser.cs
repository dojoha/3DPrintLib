using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;

namespace PrintLib.Infrastructure.Parsers;

/// <summary>Binary and ASCII STL. The format has no unit; millimetres are assumed, as slicers do.</summary>
public sealed class StlParser : IModelFileParser
{
    private const int HeaderLength = 84;
    private const int TriangleLength = 50;
    private const int TrianglesPerRead = 1024;

    public ModelFormat Format => ModelFormat.Stl;

    public string Extension => ".stl";

    public async Task<ModelInfo> ParseAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var header = new byte[HeaderLength];
        var read = await content.ReadAtLeastAsync(header, HeaderLength, false, cancellationToken);
        var declared = read == HeaderLength ? BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(80)) : 0;
        var expected = HeaderLength + ((long)declared * TriangleLength);
        var startsWithSolid = Encoding.ASCII.GetString(header, 0, read).TrimStart().StartsWith("solid", StringComparison.Ordinal);

        // Binary files may also start with "solid", so the length decides first.
        if (declared > 0 && (content.Length == expected || (!startsWithSolid && content.Length > expected)))
        {
            return await ParseBinaryAsync(content, declared, cancellationToken);
        }

        if (!startsWithSolid)
        {
            throw new InvalidModelException("stlInvalid", "Keine gültige oder eine abgeschnittene STL-Datei.");
        }

        content.Position = 0;
        return await ParseAsciiAsync(content, cancellationToken);
    }

    private static async Task<ModelInfo> ParseBinaryAsync(Stream content, uint triangles, CancellationToken cancellationToken)
    {
        var bounds = new Bounds();
        var buffer = new byte[TriangleLength * TrianglesPerRead];
        long remaining = triangles;
        while (remaining > 0)
        {
            var count = (int)Math.Min(remaining, TrianglesPerRead);
            await content.ReadExactlyAsync(buffer.AsMemory(0, count * TriangleLength), cancellationToken);
            AddTriangles(buffer.AsSpan(0, count * TriangleLength), ref bounds);
            remaining -= count;
        }

        return Result(triangles, bounds, "binär");
    }

    private static void AddTriangles(ReadOnlySpan<byte> data, ref Bounds bounds)
    {
        for (var start = 0; start < data.Length; start += TriangleLength)
        {
            // 12 bytes normal, then three vertices of three floats.
            for (var offset = start + 12; offset < start + 48; offset += 12)
            {
                bounds.Add(
                    BinaryPrimitives.ReadSingleLittleEndian(data[offset..]),
                    BinaryPrimitives.ReadSingleLittleEndian(data[(offset + 4)..]),
                    BinaryPrimitives.ReadSingleLittleEndian(data[(offset + 8)..]));
            }
        }
    }

    private static async Task<ModelInfo> ParseAsciiAsync(Stream content, CancellationToken cancellationToken)
    {
        var bounds = new Bounds();
        long vertices = 0;
        using var reader = new StreamReader(content, Encoding.ASCII, false, 65536, leaveOpen: true);
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts is ["vertex", var x, var y, var z])
            {
                bounds.Add(Number(x), Number(y), Number(z));
                vertices++;
            }
        }

        if (vertices == 0 || vertices % 3 != 0)
        {
            throw new InvalidModelException("asciiStlIncomplete", "Die ASCII-STL enthält keine vollständigen Dreiecke.");
        }

        return Result(vertices / 3, bounds, "ASCII");
    }

    private static double Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidModelException("notANumber", $"'{text}' ist keine Zahl.", new { text });

    private static ModelInfo Result(long triangles, Bounds bounds, string variant) =>
        new(triangles, bounds.ToDimensions(), new Dictionary<string, string> { ["STL-Variante"] = variant }, new PrintSettings(), null);
}
