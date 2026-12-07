using PrintLib.Application.Storage;

namespace PrintLib.UnitTests;

public class StorageLayoutTests
{
    private static readonly string Base = Path.Combine(Path.GetTempPath(), "printlib");

    private static string Dir(string name) => Path.Combine(Base, name);

    private static StorageOptions Options(string importRoots) => new()
    {
        LibraryPath = Dir("library"),
        ThumbnailPath = Dir("thumbnails"),
        ImportRoots = importRoots,
    };

    [Fact]
    public void ParsesReadOnlyAndWritableRoots()
    {
        var layout = StorageLayout.Parse(Options($"nas={Dir("nas")}; work={Dir("work")}:rw;"));

        layout.ImportRoots.Should().Equal(
            new StorageRoot("nas", Dir("nas"), false),
            new StorageRoot("work", Dir("work"), true));
    }

    [Fact]
    public void ImportRootsAreOptional() =>
        StorageLayout.Parse(Options(string.Empty)).ImportRoots.Should().BeEmpty();

    [Theory]
    [InlineData("library")]
    [InlineData("library/sub")]
    [InlineData("thumbnails")]
    [InlineData("nas/../library")]
    [InlineData("")]
    public void RejectsRootsOverlappingOtherStorage(string relative)
    {
        var parse = () => StorageLayout.Parse(Options($"nas={Dir(relative)}"));

        parse.Should().Throw<FormatException>().WithMessage("*overlap*");
    }

    [Theory]
    [InlineData("no-name-given")]
    [InlineData("Bad Name=/data")]
    [InlineData("nas=relative/path")]
    public void RejectsMalformedEntries(string entry)
    {
        var parse = () => StorageLayout.Parse(Options(entry));

        parse.Should().Throw<FormatException>();
    }

    [Theory]
    [InlineData("library")]
    [InlineData("nas")]
    public void RejectsReservedOrDuplicateNames(string name)
    {
        var parse = () => StorageLayout.Parse(Options($"nas={Dir("a")};{name}={Dir("b")}"));

        parse.Should().Throw<FormatException>().WithMessage("*twice or reserved*");
    }
}
