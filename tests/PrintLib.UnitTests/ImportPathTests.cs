using PrintLib.Application.Common;
using PrintLib.Application.Import;
using PrintLib.Application.Storage;

namespace PrintLib.UnitTests;

public sealed class ImportPathTests
{
    private static readonly StorageRoot Root =
        new("daten", Path.Combine(Path.GetTempPath(), "printlib-root"), IsWritable: false);

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData(".", "")]
    [InlineData("a/b/", "a/b")]
    [InlineData("a/../b", "b")]
    [InlineData("a/..", "")]
    public void CanonicalizesFoldersInsideTheRoot(string? folder, string expected) =>
        ImportPath.Folder(Root, folder).Should().Be(expected);

    [Theory]
    [InlineData("..")]
    [InlineData("../anderswo")]
    [InlineData("a/../../etc")]
    [InlineData("../printlib-root-daneben")]
    [InlineData("/etc")]
    public void RefusesFoldersOutsideTheRoot(string folder)
    {
        var act = () => ImportPath.Folder(Root, folder);

        act.Should().Throw<AppException>().Which.Kind.Should().Be(ErrorKind.Forbidden);
    }
}
