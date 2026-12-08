using PrintLib.Application.Storage;
using PrintLib.Domain.Import;
using PrintLib.Infrastructure.Files;

namespace PrintLib.UnitTests;

public sealed class DirectoryScannerTests : IDisposable
{
    private static readonly HashSet<string> Extensions = [".stl", ".3mf"];

    private readonly string _base = Directory.CreateTempSubdirectory("printlib-scan-").FullName;
    private readonly StorageRoot _root;

    public DirectoryScannerTests()
    {
        _root = new StorageRoot("daten", Path.Combine(_base, "root"), IsWritable: false);
        foreach (var file in new[]
        {
            "oben.stl", "oben.txt", "a/GROSS.3MF", "a/b/tief.stl",
            ".versteckt/x.stl", "node_modules/y.stl", "alt_backup/z.stl",
        })
        {
            Create(Path.Combine(_root.FullPath, file));
        }
    }

    public void Dispose() => Directory.Delete(_base, recursive: true);

    private static void Create(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    private IEnumerable<string> Scan(ImportSettings settings, string folder = "") =>
        new DirectoryScanner().Scan(_root, folder, settings, Extensions, TestContext.Current.CancellationToken)
            .Where(i => i.Problem is null)
            .Select(i => i.RelativePath);

    [Fact]
    public void FindsModelFilesRecursivelyWithoutHiddenAndExcludedFolders() =>
        Scan(new ImportSettings()).Should().BeEquivalentTo("oben.stl", "a/GROSS.3MF", "a/b/tief.stl", "alt_backup/z.stl");

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 3)]
    [InlineData(2, 4)]
    public void LimitsTheRecursionDepth(int depth, int expected) =>
        Scan(new ImportSettings { MaximumDepth = depth }).Should().HaveCount(expected);

    [Fact]
    public void AppliesNamePatternsAndCanIncludeHiddenFolders() =>
        Scan(new ImportSettings { ExcludeHidden = false, ExcludePatterns = ["*_backup", "a"] })
            .Should().BeEquivalentTo("oben.stl", ".versteckt/x.stl", "node_modules/y.stl");

    [Fact]
    public void ReportsPathsRelativeToTheRootForASubfolder() =>
        Scan(new ImportSettings(), "a/b").Should().Equal("a/b/tief.stl");

    [Fact]
    public void DoesNotFollowLinksByDefaultAndNeverOutOfTheRoot()
    {
        Create(Path.Combine(_base, "fremd", "geheim.stl"));
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(_root.FullPath, "raus"), Path.Combine(_base, "fremd"));
            Directory.CreateSymbolicLink(Path.Combine(_root.FullPath, "verweis"), Path.Combine(_root.FullPath, "a", "b"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Symbolic links need extra rights on this system.");
        }

        var ignored = Scan(new ImportSettings()).ToList();
        var followed = Scan(new ImportSettings { FollowSymlinks = true }).ToList();

        ignored.Should().NotContain(p => p.StartsWith("raus", StringComparison.Ordinal) || p.StartsWith("verweis", StringComparison.Ordinal));
        followed.Should().Equal(ignored, "a link inside the root leads to a file that is referenced once, by its real path");
    }
}
