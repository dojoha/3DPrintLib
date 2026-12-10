using System.IO.Compression;
using System.Text;
using PrintLib.Application.Library;

namespace PrintLib.UnitTests;

public sealed class ArchiveTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void EqualNamesGetANumber()
    {
        Archive.UniqueNames(["a.stl", "b.stl", "A.stl", "a.stl", "ohne", "ohne"])
            .Should().Equal("a.stl", "b.stl", "A (2).stl", "a (3).stl", "ohne", "ohne (2)");
    }

    [Fact]
    public async Task FilesAreZippedAndMissingOnesAreListed()
    {
        var storage = new MemoryStorage { ["library", "u/a.stl"] = "AAA", ["library", "u/b.stl"] = "BBB" };
        ArchiveEntry[] entries =
        [
            new("library", "u/a.stl", "a.stl"),
            new("library", "u/x/a.stl", "a (2).stl"),
            new("library", "u/b.stl", "b.stl"),
        ];
        entries[1] = entries[1] with { Path = "u/gone.stl" };

        using var output = new MemoryStream();
        await Archive.WriteAsync(output, entries, storage, Token);

        output.Position = 0;
        using var zip = new ZipArchive(output);
        zip.Entries.Select(e => e.FullName).Should().Equal("a.stl", "b.stl", "FEHLENDE-DATEIEN.txt");
        using var reader = new StreamReader(zip.GetEntry("b.stl")!.Open());
        (await reader.ReadToEndAsync(Token)).Should().Be("BBB");
        using var note = new StreamReader(zip.GetEntry("FEHLENDE-DATEIEN.txt")!.Open());
        (await note.ReadToEndAsync(Token)).Should().Contain("a (2).stl");
    }

    private sealed class MemoryStorage : IFileStorage
    {
        private readonly Dictionary<(string, string), string> files = [];

        public string this[string root, string path]
        {
            set => files[(root, path)] = value;
        }

        public Stream? OpenRead(string rootKey, string relativePath) =>
            files.TryGetValue((rootKey, relativePath), out var text) ? new MemoryStream(Encoding.UTF8.GetBytes(text)) : null;

        public Task<IStagedFile> StageAsync(string rootKey, string userFolder, Stream content, long maximumBytes, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public string Move(string rootKey, string relativePath, string targetFolder, string fileName) => throw new NotSupportedException();

        public void Delete(string rootKey, string relativePath) => throw new NotSupportedException();

        public bool IsWritable(string rootKey) => throw new NotSupportedException();

        public bool FolderExists(string rootKey, string relativePath) => throw new NotSupportedException();

        public void DeleteFolder(string rootKey, string relativePath) => throw new NotSupportedException();
    }
}
