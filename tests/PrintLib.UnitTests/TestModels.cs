using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace PrintLib.TestData;

/// <summary>Builds small but complete model files: a tetrahedron of 10 x 20 x 30 mm.</summary>
internal static class TestModels
{
    private static readonly (float X, float Y, float Z)[] Corners = [(0, 0, 0), (10, 0, 0), (0, 20, 0), (0, 0, 30)];
    private static readonly int[][] Faces = [[0, 2, 1], [0, 1, 3], [0, 3, 2], [1, 2, 3]];

    /// <summary>A minimal valid PNG of 1 x 1 pixel.</summary>
    public static byte[] Png => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    public static byte[] BinaryStl(string header = "binary")
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var headerBytes = new byte[80];
        Encoding.ASCII.GetBytes(header, headerBytes);
        writer.Write(headerBytes);
        writer.Write((uint)Faces.Length);
        foreach (var face in Faces)
        {
            writer.Write(new byte[12]);
            foreach (var index in face)
            {
                writer.Write(Corners[index].X);
                writer.Write(Corners[index].Y);
                writer.Write(Corners[index].Z);
            }

            writer.Write((ushort)0);
        }

        writer.Flush();
        return stream.ToArray();
    }

    public static byte[] AsciiStl()
    {
        var text = new StringBuilder("solid test\n");
        foreach (var face in Faces)
        {
            text.Append("facet normal 0 0 0\nouter loop\n");
            foreach (var index in face)
            {
                var (x, y, z) = Corners[index];
                text.Append(CultureInfo.InvariantCulture, $"vertex {x} {y} {z}\n");
            }

            text.Append("endloop\nendfacet\n");
        }

        return Encoding.ASCII.GetBytes(text.Append("endsolid test\n").ToString());
    }

    /// <summary>Laid out like a Bambu Studio / OrcaSlicer project: the mesh is in a separate part.</summary>
    public static byte[] ThreeMf(bool withSlicerData = true)
    {
        const string Core = "http://schemas.microsoft.com/3dmanufacturing/core/2015/02";
        const string Production = "http://schemas.microsoft.com/3dmanufacturing/production/2015/06";

        var mesh = new StringBuilder("<mesh><vertices>");
        foreach (var (x, y, z) in Corners)
        {
            mesh.Append(CultureInfo.InvariantCulture, $"<vertex x=\"{x}\" y=\"{y}\" z=\"{z}\"/>");
        }

        mesh.Append("</vertices><triangles>");
        foreach (var face in Faces)
        {
            mesh.Append(CultureInfo.InvariantCulture, $"<triangle v1=\"{face[0]}\" v2=\"{face[1]}\" v3=\"{face[2]}\"/>");
        }

        mesh.Append("</triangles></mesh>");

        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "_rels/.rels", """
                <?xml version="1.0" encoding="UTF-8"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Target="/3D/3dmodel.model" Id="r1" Type="http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel"/>
                </Relationships>
                """);

            // Two instances side by side, 100 mm apart.
            Add(zip, "3D/3dmodel.model", $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <model unit="millimeter" xmlns="{Core}" xmlns:p="{Production}">
                  <metadata name="Title">Tetraeder</metadata>
                  <metadata name="Designer">Test</metadata>
                  <resources>
                    <object id="2" type="model">
                      <components><component p:path="/3D/Objects/object_1.model" objectid="1" transform="1 0 0 0 1 0 0 0 1 0 0 0"/></components>
                    </object>
                  </resources>
                  <build>
                    <item objectid="2" transform="1 0 0 0 1 0 0 0 1 0 0 0"/>
                    <item objectid="2" transform="1 0 0 0 1 0 0 0 1 100 0 0"/>
                  </build>
                </model>
                """);
            Add(zip, "3D/Objects/object_1.model", $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <model unit="millimeter" xmlns="{Core}"><resources><object id="1" type="model">{mesh}</object></resources></model>
                """);

            if (withSlicerData)
            {
                Add(zip, "Metadata/project_settings.config", """
                    {
                      "layer_height": "0.2",
                      "sparse_infill_density": "15%",
                      "enable_support": "1",
                      "nozzle_diameter": ["0.4"],
                      "wall_loops": "3",
                      "filament_type": ["PETG"],
                      "printer_model": "Test Printer"
                    }
                    """);
                Add(zip, "Metadata/slice_info.config", """
                    <?xml version="1.0" encoding="UTF-8"?>
                    <config><plate><metadata key="prediction" value="3900"/><metadata key="weight" value="12.50"/></plate></config>
                    """);
                using var thumbnail = zip.CreateEntry("Metadata/plate_1.png").Open();
                thumbnail.Write(Png);
            }
        }

        return stream.ToArray();
    }

    private static void Add(ZipArchive zip, string path, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
