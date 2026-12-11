using System.Text;
using FluentAssertions;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;
using PrintLib.Infrastructure.Parsers;

namespace PrintLib.UnitTests;

public sealed class GcodeFormatTests
{
    private static readonly GcodeParser Parser = new();

    [Fact]
    public async Task A_text_file_is_accepted_without_preview_or_size()
    {
        using var content = new MemoryStream(Encoding.ASCII.GetBytes("; generated\nG28\nG1 X10 Y10\n"));

        var info = await Parser.ParseAsync(content, TestContext.Current.CancellationToken);

        Parser.Format.Should().Be(ModelFormat.Gcode);
        Parser.Extension.Should().Be(".gcode");
        info.ThumbnailPng.Should().BeNull();
        info.Dimensions.Should().BeNull();
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 71, 0, 1, 2 })]
    public async Task Empty_or_binary_content_is_rejected(byte[] bytes)
    {
        using var content = new MemoryStream(bytes);

        var act = () => Parser.ParseAsync(content, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidModelException>();
    }
}
