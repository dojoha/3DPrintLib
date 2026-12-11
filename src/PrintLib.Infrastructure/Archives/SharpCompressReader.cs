using SharpCryptographicException = SharpCompress.Common.CryptographicException;
using PrintLib.Application.Archives;
using PrintLib.Application.Common;
using SharpCompress.Archives;
using SharpCompress.Common;

using SharpCompress.Readers;

namespace PrintLib.Infrastructure.Archives;

/// <summary>Reads zip, rar and 7z with SharpCompress.</summary>
public sealed class SharpCompressReader : IArchiveReader
{
    public IOpenedArchive Open(Stream content)
    {
        ArgumentNullException.ThrowIfNull(content);
        try
        {
            var archive = ArchiveFactory.OpenArchive(content, ReaderOptions.ForExternalStream);
            try
            {
                if (archive.IsEncrypted || archive.Entries.Any(e => e.IsEncrypted))
                {
                    throw new AppException(ErrorKind.Invalid, "archiveEncrypted", "Das Archiv ist passwortgeschützt.");
                }

                // 7z does not fill these fields reliably (single files were reported as split); a split 7z cannot be read from one stream anyway.
                if (archive.Type != ArchiveType.SevenZip && archive.Entries.Any(e => e.IsSplitAfter || e.VolumeIndexFirst != 0))
                {
                    throw new AppException(ErrorKind.Invalid, "archiveMultipart", "Mehrteilige Archive werden nicht unterstützt.");
                }

                return new Opened(archive);
            }
            catch
            {
                archive.Dispose();
                throw;
            }
        }
        catch (AppException)
        {
            throw;
        }
#pragma warning disable CA1031 // Whatever the library throws for a broken file means: not readable.
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw exception is System.Security.Cryptography.CryptographicException or SharpCryptographicException
                ? new AppException(ErrorKind.Invalid, "archiveEncrypted", "Das Archiv ist passwortgeschützt.")
                : new AppException(ErrorKind.Invalid, "archiveUnreadable", "Das Archiv lässt sich nicht lesen.");
        }
#pragma warning restore CA1031
    }

    private sealed class Opened : IOpenedArchive
    {
        private readonly IArchive _archive;

        public Opened(IArchive archive)
        {
            _archive = archive;
            Items = [.. archive.Entries.Where(e => !e.IsDirectory && e.Key is not null).Select(e => new ArchiveItem(e.Key!, Math.Max(0, e.Size)))];
        }

        public IReadOnlyList<ArchiveItem> Items { get; }

        public async Task ExtractAsync(Func<ArchiveItem, Stream, Task> onFile, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(onFile);
            try
            {
                // Solid archives (and 7z) must be read from the start; others give each file at random.
                if (_archive.IsSolid || _archive.Type == ArchiveType.SevenZip)
                {
                    using var reader = _archive.ExtractAllEntries();
                    while (reader.MoveToNextEntry())
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var entry = reader.Entry;
                        if (entry.IsDirectory || entry.Key is null)
                        {
                            continue;
                        }

                        await using var stream = reader.OpenEntryStream();
                        await onFile(new ArchiveItem(entry.Key, Math.Max(0, entry.Size)), stream);
                    }

                    return;
                }

                foreach (var entry in _archive.Entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (entry.IsDirectory || entry.Key is null)
                    {
                        continue;
                    }

                    await using var stream = entry.OpenEntryStream();
                    await onFile(new ArchiveItem(entry.Key, Math.Max(0, entry.Size)), stream);
                }
            }
            catch (Exception exception) when (exception is InvalidFormatException or ExtractionException or System.Security.Cryptography.CryptographicException or SharpCryptographicException or EndOfStreamException)
            {
                throw new AppException(ErrorKind.Invalid, "archiveUnreadable", "Das Archiv lässt sich nicht lesen.");
            }
        }

        public void Dispose() => _archive.Dispose();
    }
}
