using Microsoft.Extensions.Logging;
using PrintLib.Application.Common;
using PrintLib.Application.Import;
using PrintLib.Application.Library;
using PrintLib.Application.Projects;
using PrintLib.Application.Storage;

namespace PrintLib.Application.Archives;

/// <summary>
/// Unpacks one archive. Only models: a folder of the library named like the archive. Anything else inside:
/// a project of that name that receives all files with their folders.
/// </summary>
public sealed partial class ArchiveRunner(
    IArchiveReader reader,
    IFileStorage storage,
    ILibraryRepository repository,
    LibraryService library,
    ProjectService projects,
    ILogger<ArchiveRunner> logger)
{
    /// <summary>Upper limits against archives that claim little and unpack to a lot.</summary>
    public const int MaximumFiles = 20_000;

    public const long MaximumUnpackedBytes = 20L * 1024 * 1024 * 1024;

    private const int MaximumNames = 200;

    public async Task RunAsync(ArchiveJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (!job.TryStart())
        {
            return;
        }

        try
        {
            await UnpackAsync(job, cancellationToken);
            job.Finish(ImportJobState.Completed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            job.Finish(ImportJobState.Cancelled);
        }
        catch (AppException exception)
        {
            job.Finish(ImportJobState.Failed, new Localized(exception.Code, exception.Args));
        }
#pragma warning disable CA1031 // The job reports the failure, the worker goes on with the next one.
        catch (Exception exception)
        {
            LogJobFailed(exception, job.Id);
            job.Finish(ImportJobState.Failed, new Localized("archiveFailed", ErrorArgs.From(null)));
        }
#pragma warning restore CA1031
        finally
        {
            storage.Delete(StorageRoot.LibraryKey, job.StoredPath);
        }
    }

    private async Task UnpackAsync(ArchiveJob job, CancellationToken cancellationToken)
    {
        await using var content = storage.OpenRead(StorageRoot.LibraryKey, job.StoredPath)
            ?? throw new AppException(ErrorKind.NotFound, "fileGone", "Die Datei ist nicht mehr vorhanden.");
        using var archive = reader.Open(content);

        // Paths that could leave the target folder are not unpacked; operating system leftovers are ignored.
        var accepted = new Dictionary<string, ArchivePath>(StringComparer.Ordinal);
        foreach (var item in archive.Items)
        {
            if (ArchivePaths.Normalize(item.Path) is not { } path)
            {
                job.Add(item.Path, ImportOutcome.Failed, new Localized("archiveUnsafePath", ErrorArgs.From(null)));
                continue;
            }

            if (!ArchivePaths.IsJunk(path))
            {
                accepted[item.Path] = path;
            }
        }

        if (accepted.Count == 0)
        {
            throw new AppException(ErrorKind.Invalid, "archiveEmpty", "Das Archiv enthält keine Dateien.");
        }

        if (accepted.Count > MaximumFiles)
        {
            throw new AppException(ErrorKind.Invalid, "archiveTooManyFiles", $"Das Archiv enthält mehr als {MaximumFiles} Dateien.", new { max = MaximumFiles });
        }

        if (archive.Items.Sum(i => i.Size) > MaximumUnpackedBytes)
        {
            throw new AppException(ErrorKind.Invalid, "archiveTooLarge", "Das Archiv wäre entpackt zu groß.", new { max = MaximumUnpackedBytes / (1024 * 1024 * 1024) });
        }

        var stripped = ArchivePaths.StripCommonRoot([.. accepted.Values]);
        var targets = accepted.Keys.Zip(stripped).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal);
        var onlyModels = targets.Values.All(p => ArchivePaths.IsModel(p.Name));

        Guid? projectId = null;
        string target;
        if (onlyModels)
        {
            target = FreeFolderName(ArchivePaths.FolderName(job.ArchiveName));
            job.SetTarget(ArchiveTarget.Folder, target, null, targets.Count);
        }
        else
        {
            var project = await CreateProjectAsync(ArchivePaths.FolderName(job.ArchiveName), cancellationToken);
            projectId = project.Id;
            target = project.Name;
            job.SetTarget(ArchiveTarget.Project, target, project.Id, targets.Count);
        }

        long unpacked = 0;
        await archive.ExtractAsync(
            async (item, stream) =>
            {
                if (!targets.TryGetValue(item.Path, out var path))
                {
                    return;
                }

                cancellationToken.ThrowIfCancellationRequested();
                job.SetCurrent(path.Full);
                try
                {
                    // Counted while reading, as the sizes in the header cannot be trusted.
                    await using var counted = new LimitedStream(stream, () => MaximumUnpackedBytes - unpacked, read => unpacked += read);
                    if (projectId is { } id)
                    {
                        await projects.UploadAsync(id, counted, path.Name, path.Folder, cancellationToken);
                        job.Add(path.Full, ImportOutcome.Imported);
                        return;
                    }

                    var folder = path.Folder.Length == 0 ? target : $"{target}/{path.Folder}";
                    var result = await library.UploadAsync(counted, path.Name, folder, allowDuplicate: false, cancellationToken);
                    if (result.File is null)
                    {
                        var of = LibraryService.DisplayPath(result.Duplicates[0]);
                        job.Add(path.Full, ImportOutcome.Duplicate, new Localized("duplicateSkipped", ErrorArgs.From(new { path = of })));
                    }
                    else
                    {
                        job.Add(path.Full, ImportOutcome.Imported);
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
#pragma warning disable CA1031 // One broken file must not stop the others.
                catch (Exception exception)
                {
                    var reason = exception switch
                    {
                        AppException app => new Localized(app.Code, app.Args),
                        InvalidModelException model => model.Reason,
                        _ => new Localized("unexpected", ErrorArgs.From(null)),
                    };
                    job.Add(path.Full, ImportOutcome.Failed, reason);
                    LogFileFailed(exception, path.Full);
                }
#pragma warning restore CA1031
                finally
                {
                    // Thousands of files must not pile up in the change tracker.
                    repository.DiscardTracked();
                }
            },
            cancellationToken);
    }

    private string FreeFolderName(string name)
    {
        for (var number = 1; number <= MaximumNames; number++)
        {
            var candidate = ArchivePaths.Numbered(name, number);
            if (!storage.FolderExists(StorageRoot.LibraryKey, candidate))
            {
                return candidate;
            }
        }

        throw new AppException(ErrorKind.Conflict, "tooManySameName", "Es gibt zu viele Dateien mit diesem Namen.");
    }

    private async Task<Domain.Projects.Project> CreateProjectAsync(string name, CancellationToken cancellationToken)
    {
        for (var number = 1; ; number++)
        {
            try
            {
                return await projects.CreateAsync(new CreateProjectRequest(ArchivePaths.Numbered(name, number)), cancellationToken);
            }
            catch (AppException exception) when (exception.Code == "projectNameTaken" && number < MaximumNames)
            {
                // Try the next number.
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unpacking the archive of job {JobId} failed")]
    private partial void LogJobFailed(Exception exception, Guid jobId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A file of an archive could not be taken over: {Path}")]
    private partial void LogFileFailed(Exception exception, string path);
}

/// <summary>Passes reading through and stops when more is unpacked than allowed.</summary>
internal sealed class LimitedStream(Stream inner, Func<long> remaining, Action<int> counted) : Stream
{
    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = await inner.ReadAsync(buffer, cancellationToken);
        Count(read);
        return read;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = inner.Read(buffer, offset, count);
        Count(read);
        return read;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private void Count(int read)
    {
        counted(read);
        if (remaining() < 0)
        {
            throw new AppException(ErrorKind.Invalid, "archiveTooLarge", "Das Archiv wäre entpackt zu groß.", new { max = ArchiveRunner.MaximumUnpackedBytes / (1024 * 1024 * 1024) });
        }
    }
}
