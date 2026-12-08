using System.Buffers.Binary;
using System.IO.Compression;
using PrintLib.Application.Library;
using PrintLib.Application.Processing;
using PrintLib.Domain.Library;
using PrintLib.Infrastructure.Rendering;
using PrintLib.TestData;

namespace PrintLib.UnitTests;

public sealed class ProcessingTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The alpha values of a PNG written by the renderer (RGBA, no filters).</summary>
    private static byte[] Alpha(byte[] png)
    {
        var size = ThumbnailRenderer.Size;
        BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)).Should().Be(size);
        var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(33));
        using var zlib = new ZLibStream(new MemoryStream(png, 41, length), CompressionMode.Decompress);
        var raw = new byte[size * ((size * 4) + 1)];
        zlib.ReadExactly(raw);
        return [.. Enumerable.Range(0, size * size).Select(i => raw[((i / size) * ((size * 4) + 1)) + 1 + ((i % size) * 4) + 3])];
    }

    public static TheoryData<ModelFormat, string> Models => new()
    {
        { ModelFormat.Stl, "binary" },
        { ModelFormat.Stl, "ascii" },
        { ModelFormat.ThreeMf, "3mf" },
    };

    [Theory]
    [MemberData(nameof(Models))]
    public void DrawsAModelInTheMiddleOfATransparentImage(ModelFormat format, string kind)
    {
        var data = kind switch
        {
            "binary" => TestModels.BinaryStl(),
            "ascii" => TestModels.AsciiStl(),
            _ => TestModels.ThreeMf(),
        };

        var alpha = Alpha(new ThumbnailRenderer().Render(new MemoryStream(data), format, Token));

        alpha[0].Should().Be(0, "the corner is empty");
        alpha.Count(a => a == 255).Should().BeGreaterThan(1000);
    }

    [Fact]
    public void RefusesBrokenContent()
    {
        var render = () => new ThumbnailRenderer().Render(new MemoryStream("kein Modell"u8.ToArray()), ModelFormat.Stl, Token);

        render.Should().Throw<InvalidModelException>();
    }

    [Fact]
    public async Task TheMemoryBudgetMakesWaitUntilThereIsRoom()
    {
        var budget = new MemoryBudget(100);
        var first = await budget.ReserveAsync(80, Token);

        // More than everything is handled alone instead of never.
        var huge = budget.ReserveAsync(500, Token);
        var small = budget.ReserveAsync(10, Token);
        huge.IsCompleted.Should().BeFalse();
        small.IsCompleted.Should().BeFalse("the waiting ones are served in order");

        first.Dispose();
        (await huge).Dispose();
        (await small).Dispose();
    }

    [Fact]
    public async Task ACancelledWaitLetsTheNextOneIn()
    {
        var budget = new MemoryBudget(100);
        using var first = await budget.ReserveAsync(80, Token);
        using var cancellation = new CancellationTokenSource();
        var large = budget.ReserveAsync(50, cancellation.Token);
        var small = budget.ReserveAsync(20, Token);

        await cancellation.CancelAsync();

        await FluentActions.Awaiting(() => large).Should().ThrowAsync<OperationCanceledException>();
        (await small).Dispose();
    }
}
