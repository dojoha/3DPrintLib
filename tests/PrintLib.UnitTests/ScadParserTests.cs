using System.Text;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;
using PrintLib.Infrastructure.Parsers;

namespace PrintLib.UnitTests;

public sealed class ScadParserTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OpenScad_source_is_accepted_without_a_model()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("difference() { cube(10); cylinder(h = 12, r = 3); }"));

        var info = await new ScadParser().ParseAsync(content, Token);

        info.ThumbnailPng.Should().BeNull();
        info.Dimensions.Should().BeNull();
        info.TriangleCount.Should().Be(0);
        new ScadParser().Format.Should().Be(ModelFormat.Scad);
        new ScadParser().Extension.Should().Be(".scad");
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0x50, 0x4b, 0x00, 0x03 })]
    public async Task Empty_and_binary_files_are_rejected(byte[] bytes)
    {
        using var content = new MemoryStream(bytes);

        var parse = () => new ScadParser().ParseAsync(content, Token);

        (await parse.Should().ThrowAsync<InvalidModelException>()).Which.Code.Should().Be("scadInvalid");
    }
}
