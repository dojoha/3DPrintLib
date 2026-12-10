namespace PrintLib.Application.Archives;

/// <summary>A file inside an archive. The path is as the archive stores it and not yet checked.</summary>
public sealed record ArchiveItem(string Path, long Size);

/// <summary>Reads zip, rar and 7z archives.</summary>
public interface IArchiveReader
{
    /// <param name="content">A seekable stream; it stays open and belongs to the caller.</param>
    /// <exception cref="Common.AppException">The archive is encrypted, incomplete or not readable.</exception>
    IOpenedArchive Open(Stream content);
}

public interface IOpenedArchive : IDisposable
{
    /// <summary>The files, without folders.</summary>
    IReadOnlyList<ArchiveItem> Items { get; }

    /// <summary>
    /// Hands out the files one after the other, as the archive stores them. A file that is not read is skipped.
    /// </summary>
    Task ExtractAsync(Func<ArchiveItem, Stream, Task> onFile, CancellationToken cancellationToken);
}
