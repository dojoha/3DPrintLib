using System.IO.Compression;
using System.Text;
using PrintLib.Application.Archives;
using PrintLib.Application.Common;
using PrintLib.Infrastructure.Archives;

namespace PrintLib.UnitTests;

public class ArchiveUnpackTests
{
    [Theory]
    [InlineData("a.zip", true)]
    [InlineData("A.RAR", true)]
    [InlineData("figur.7z", true)]
    [InlineData("a.tar", false)]
    [InlineData("a.stl", false)]
    public void RecognisesArchives(string name, bool expected) => ArchivePaths.IsArchive(name).Should().Be(expected);

    [Theory]
    [InlineData("a/b/c.stl", "a/b", "c.stl")]
    [InlineData("c.stl", "", "c.stl")]
    [InlineData("a\\b.stl", "a", "b.stl")]
    [InlineData("//a//b.stl", null, null)]
    public void NormalizesPaths(string path, string? folder, string? name)
    {
        var result = ArchivePaths.Normalize(path);
        if (folder is null)
        {
            result.Should().BeNull();
            return;
        }

        result.Should().Be(new ArchivePath(folder, name!));
    }

    [Theory]
    [InlineData("../evil.stl")]
    [InlineData("a/../../evil.stl")]
    [InlineData("/etc/passwd")]
    [InlineData("C:/Windows/x.stl")]
    [InlineData("C:\\x.stl")]
    [InlineData("a/./b.stl")]
    [InlineData("")]
    public void RejectsPathsThatLeaveTheTarget(string path) => ArchivePaths.Normalize(path).Should().BeNull();

    [Fact]
    public void IgnoresLeftoversOfOperatingSystems()
    {
        ArchivePaths.IsJunk(new ArchivePath("__MACOSX/a", "x.stl")).Should().BeTrue();
        ArchivePaths.IsJunk(new ArchivePath("a", ".DS_Store")).Should().BeTrue();
        ArchivePaths.IsJunk(new ArchivePath("a", "Thumbs.db")).Should().BeTrue();
        ArchivePaths.IsJunk(new ArchivePath("a", "._x.stl")).Should().BeTrue();
        ArchivePaths.IsJunk(new ArchivePath("a", "x.stl")).Should().BeFalse();
    }

    [Fact]
    public void DropsAFolderThatHoldsEverything()
    {
        ArchivePath[] paths = [new("Figur", "a.stl"), new("Figur/Teile", "b.stl")];

        ArchivePaths.StripCommonRoot(paths).Should().Equal(new ArchivePath("", "a.stl"), new ArchivePath("Teile", "b.stl"));
    }

    [Fact]
    public void KeepsFoldersThatDiffer()
    {
        ArchivePath[] paths = [new("A", "a.stl"), new("B", "b.stl")];
        ArchivePath[] withTop = [new("", "a.stl"), new("B", "b.stl")];

        ArchivePaths.StripCommonRoot(paths).Should().Equal(paths);
        ArchivePaths.StripCommonRoot(withTop).Should().Equal(withTop);
    }

    [Theory]
    [InlineData("Figuren.zip", "Figuren")]
    [InlineData("a/b/Drache v2.7z", "Drache v2")]
    [InlineData("a:b?.rar", "a_b_")]
    [InlineData(".hidden.zip", "hidden")]
    [InlineData("CON.zip", "Archiv")]
    [InlineData("....zip", "Archiv")]
    public void NamesTheFolderLikeTheArchive(string archive, string expected) => ArchivePaths.FolderName(archive).Should().Be(expected);

    [Fact]
    public void NumbersTakenNames()
    {
        ArchivePaths.Numbered("Figuren", 1).Should().Be("Figuren");
        ArchivePaths.Numbered("Figuren", 2).Should().Be("Figuren (2)");
    }

    private static MemoryStream Zip(params (string Name, string Content)[] files)
    {
        var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in files)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), Encoding.UTF8);
                writer.Write(content);
            }
        }

        buffer.Position = 0;
        return buffer;
    }

    [Fact]
    public async Task ReadsFilesOfAZipOneAfterTheOther()
    {
        using var content = Zip(("Teile/a.stl", "AAA"), ("b.3mf", "BB"), ("Teile/", string.Empty));
        using var archive = new SharpCompressReader().Open(content);

        archive.Items.Select(i => i.Path).Should().BeEquivalentTo(["Teile/a.stl", "b.3mf"]);
        var read = new Dictionary<string, string>();
        await archive.ExtractAsync(
            async (item, stream) =>
            {
                using var reader = new StreamReader(stream);
                read[item.Path] = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
            },
            TestContext.Current.CancellationToken);

        read.Should().Equal(new Dictionary<string, string> { ["Teile/a.stl"] = "AAA", ["b.3mf"] = "BB" });
    }

    [Fact]
    public async Task SkipsFilesThatAreNotRead()
    {
        using var content = Zip(("a.stl", "AAA"), ("b.stl", "BBB"));
        using var archive = new SharpCompressReader().Open(content);

        var names = new List<string>();
        await archive.ExtractAsync((item, _) => { names.Add(item.Path); return Task.CompletedTask; }, TestContext.Current.CancellationToken);

        names.Should().Equal("a.stl", "b.stl");
    }

    [Fact]
    public void RejectsWhatIsNoArchive()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("das ist kein Archiv"));

        var act = () => new SharpCompressReader().Open(content);

        act.Should().Throw<AppException>().Which.Code.Should().Be("archiveUnreadable");
    }
}
