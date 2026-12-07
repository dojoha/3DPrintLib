namespace PrintLib.Application.Storage;

/// <summary>A directory that file references are relative to (ADR 0003).</summary>
public sealed record StorageRoot(string Key, string FullPath, bool IsWritable)
{
    public const string LibraryKey = "library";
}
