using System.Text;
using PrintLib.Application.Common;
using PrintLib.Application.Library;
using PrintLib.Application.Storage;
using PrintLib.Infrastructure.Files;

namespace PrintLib.UnitTests;

public sealed class FileStorageTests : IDisposable
{
    private readonly string _base = Directory.CreateTempSubdirectory("printlib-files-").FullName;
    private readonly FileStorage _storage;

    public FileStorageTests() => _storage = new FileStorage(StorageLayout.Parse(new StorageOptions
    {
        LibraryPath = Path.Combine(_base, "library"),
        ThumbnailPath = Path.Combine(_base, "thumbnails"),
    }));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_base, recursive: true);

    private async Task<string> Store(string content, string name = "part.stl")
    {
        await using var staged = await _storage.StageAsync(
            "library", "user", new MemoryStream(Encoding.ASCII.GetBytes(content)), 100, Ct);
        return staged.Commit("user/folder", name);
    }

    [Fact]
    public async Task ComputesSha256WhileStoring()
    {
        await using var staged = await _storage.StageAsync("library", "user", new MemoryStream("abc"u8.ToArray()), 100, Ct);

        staged.Sha256.Should().Be("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
        staged.Length.Should().Be(3);
    }

    [Fact]
    public async Task NeverOverwritesAnExistingFile()
    {
        (await Store("one")).Should().Be("user/folder/part.stl");
        (await Store("two")).Should().Be("user/folder/part (2).stl");

        File.ReadAllText(Path.Combine(_base, "library", "user", "folder", "part.stl")).Should().Be("one");
    }

    [Fact]
    public async Task LeavesNothingBehindWhenTheFileIsTooLarge()
    {
        var store = () => Store(new string('x', 101));

        await store.Should().ThrowAsync<AppException>();
        Directory.GetFiles(_base, "*", SearchOption.AllDirectories).Should().BeEmpty();
    }

    [Theory]
    [InlineData("../outside.stl")]
    [InlineData("user/../../outside.stl")]
    public void RefusesPathsOutsideTheRoot(string path)
    {
        var open = () => _storage.OpenRead("library", path);

        open.Should().Throw<AppException>().Which.Kind.Should().Be(ErrorKind.Forbidden);
    }

    [Theory]
    [InlineData("../other")]
    [InlineData("a/./b")]
    [InlineData("a/.hidden")]
    [InlineData("CON")]
    [InlineData("c:/windows")]
    public void FolderNamesAreValidated(string folder)
    {
        var check = () => LibraryPath.Folder(folder);

        check.Should().Throw<AppException>();
    }

    [Fact]
    public void FoldersAreNormalized() => LibraryPath.Folder("/a\\b//c/").Should().Be("a/b/c");
}
