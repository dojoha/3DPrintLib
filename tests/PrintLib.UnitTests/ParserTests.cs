using System.IO.Compression;
using System.Text;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;
using PrintLib.Infrastructure.Parsers;
using PrintLib.TestData;

namespace PrintLib.UnitTests;

public class ParserTests
{
    private static Task<ModelInfo> Parse(IModelFileParser parser, byte[] content) =>
        parser.ParseAsync(new MemoryStream(content), TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("binary")]
    [InlineData("solid exported by a CAD tool")]
    public async Task ReadsBinaryStlEvenIfItStartsWithSolid(string header)
    {
        var info = await Parse(new StlParser(), TestModels.BinaryStl(header));

        info.TriangleCount.Should().Be(4);
        info.Dimensions.Should().Be(new Dimensions(10, 20, 30));
    }

    [Fact]
    public async Task ReadsAsciiStl()
    {
        var info = await Parse(new StlParser(), TestModels.AsciiStl());

        info.TriangleCount.Should().Be(4);
        info.Dimensions.Should().Be(new Dimensions(10, 20, 30));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a model")]
    [InlineData("solid x\nvertex 1 2 three\n")]
    [InlineData("solid x\nvertex 1 2 3\nendsolid x\n")]
    [InlineData("solid x\nvertex NaN 0 0\nvertex 1 0 0\nvertex 0 1 0\n")]
    public async Task RejectsBrokenStl(string content)
    {
        var parse = () => Parse(new StlParser(), Encoding.ASCII.GetBytes(content));

        await parse.Should().ThrowAsync<InvalidModelException>();
    }

    [Fact]
    public async Task RejectsTruncatedBinaryStl()
    {
        var parse = () => Parse(new StlParser(), TestModels.BinaryStl()[..^20]);

        await parse.Should().ThrowAsync<InvalidModelException>();
    }

    [Fact]
    public async Task ReadsSlicerProject()
    {
        var info = await Parse(new ThreeMfParser(), TestModels.ThreeMf());

        info.TriangleCount.Should().Be(8);
        info.Dimensions.Should().Be(new Dimensions(110, 20, 30));
        info.Metadata.Should().Contain("Title", "Tetraeder")
            .And.Contain("Geschätzte Druckzeit", "1 h 5 min")
            .And.Contain("Geschätztes Gewicht", "12.5 g");
        info.PrintSettings.Should().Be(new PrintSettings
        {
            LayerHeightMm = 0.2,
            InfillPercent = 15,
            Supports = true,
            NozzleDiameterMm = 0.4,
            WallLoops = 3,
            Material = "PETG",
            Printer = "Test Printer",
        });
        info.ThumbnailPng.Should().Equal(TestModels.Png);
    }

    [Fact]
    public async Task SlicerDataIsOptional()
    {
        var info = await Parse(new ThreeMfParser(), TestModels.ThreeMf(withSlicerData: false));

        info.ThumbnailPng.Should().BeNull();
        info.PrintSettings.Should().Be(new PrintSettings());
    }

    [Fact]
    public async Task RejectsDamagedArchives()
    {
        var parse = () => Parse(new ThreeMfParser(), TestModels.ThreeMf()[..100]);

        await parse.Should().ThrowAsync<InvalidModelException>();
    }

    [Fact]
    public async Task RejectsXmlWithDocumentTypeDefinition()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(zip.CreateEntry("3D/3dmodel.model").Open());
            writer.Write("<!DOCTYPE model [<!ENTITY a \"aaaa\">]><model>&a;</model>");
        }

        var parse = () => Parse(new ThreeMfParser(), stream.ToArray());

        await parse.Should().ThrowAsync<InvalidModelException>();
    }
}
