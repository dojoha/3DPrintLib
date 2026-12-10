using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Library;
using PrintLib.Application.Storage;

namespace PrintLib.Application.Archives;

/// <summary>Takes archives in. They are only stored here, as fast as the upload allows; a worker unpacks them.</summary>
public sealed class ArchiveService(
    IFileStorage storage,
    ArchiveJobs jobs,
    ICurrentUser currentUser,
    TimeProvider time,
    IOptions<LibraryOptions> options)
{
    /// <summary>Received archives wait here until they are unpacked; the folder is hidden from the library.</summary>
    public const string HiddenFolder = ".archives";

    public async Task<ArchiveJob> StartAsync(Stream content, string fileName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var name = fileName.Replace('\\', '/').Split('/')[^1];
        if (!ArchivePaths.IsArchive(name))
        {
            throw new AppException(ErrorKind.Invalid, "archiveUnsupported", "Es werden nur zip, rar und 7z unterstützt.");
        }

        await using var staged = await storage.StageAsync(
            StorageRoot.LibraryKey, HiddenFolder, content, options.Value.MaximumArchiveBytes, cancellationToken);
        var stored = staged.Commit(HiddenFolder, $"{Guid.NewGuid():N}{Path.GetExtension(name).ToLowerInvariant()}");
        var job = new ArchiveJob
        {
            OwnerId = currentUser.Id,
            ArchiveName = name,
            StoredPath = stored,
            CreatedAtUtc = time.GetUtcNow().UtcDateTime,
        };
        jobs.Enqueue(job);
        return job;
    }

    public ArchiveJob Get(Guid id) =>
        jobs.Find(currentUser.Id, id)
        ?? throw new AppException(ErrorKind.NotFound, "archiveJobNotFound", "Dieser Auftrag ist unbekannt.");
}
