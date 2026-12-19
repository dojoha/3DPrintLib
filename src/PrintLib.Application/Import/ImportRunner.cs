using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Library;
using PrintLib.Application.Processing;
using PrintLib.Application.Projects;
using PrintLib.Application.Storage;
using PrintLib.Domain.Import;
using PrintLib.Domain.Library;

namespace PrintLib.Application.Import;

/// <summary>Executes one import job. Files are referenced where they are; nothing is copied or changed.</summary>
public sealed partial class ImportRunner(
    ILibraryRepository repository,
    IImportStore store,
    IDirectoryScanner scanner,
    IFileStorage storage,
    IThumbnailStore thumbnails,
    IEnumerable<IModelFileParser> parsers,
    StorageLayout layout,
    TimeProvider time,
    IOptions<LibraryOptions> options,
    IOptions<ProcessingOptions> processing,
    MemoryBudget memory,
    ILogger<ImportRunner> logger)
{
    private const int MaximumPathLength = 600;
    private const long MaximumBufferedBytes = 1024L * 1024 * 1024;

    private sealed record Prepared(
        string Path, ModelFormat Format, long Size, string Hash, ModelInfo? Info, Exception? Failure);

    public async Task RunAsync(ImportJob job, CancellationToken stoppingToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (!job.TryStart())
        {
            return;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, job.Cancellation);
        var cancellationToken = linked.Token;
        try
        {
            // Checked again here: the grant may have been withdrawn since the job was queued.
            var root = job.RootKey == StorageRoot.LibraryKey
                ? layout.Library
                : layout.ImportRoots.FirstOrDefault(r => r.Key == job.RootKey);
            if (root is null
                || (root.Key != StorageRoot.LibraryKey && !(await store.ListGrantsAsync(job.OwnerId, cancellationToken)).Contains(job.RootKey)))
            {
                job.Finish(ImportJobState.Failed, new Localized("rootNotShared", ErrorArgs.From(null)));
                return;
            }

            var extensions = parsers.Select(p => p.Extension).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var items = scanner.Scan(root, job.Folder, job.Settings, extensions, cancellationToken);
            if (root.Key == StorageRoot.LibraryKey)
            {
                // Files of projects lie there under ids; they are managed in the project.
                items = [.. items.Where(i => !i.RelativePath.StartsWith(ProjectService.HiddenFolder + "/", StringComparison.Ordinal))];
            }

            job.SetFound(items.Count(i => i.Problem is null));

            var known = (await repository.ListPathsAsync(job.OwnerId, cancellationToken))
                .Where(p => p.RootKey == root.Key)
                .Select(p => p.RelativePath)
                .ToHashSet(StringComparer.Ordinal);

            // Duplicates among the files of this run, which a dry run does not find in the database.
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);

            // Files that were started are finished even after a stop; only the app shutting down interrupts them.
            await ImportAllAsync(job, items, known, seen, stoppingToken);
            if (job.Cancellation.IsCancellationRequested)
            {
                job.Finish(ImportJobState.Cancelled);
                return;
            }

            await RemoveMissingAsync(job, items, cancellationToken);

            if (!job.DryRun)
            {
                await SaveSourceAsync(job, cancellationToken);
            }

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
            job.Finish(ImportJobState.Failed, new Localized("importAborted", ErrorArgs.From(null)));
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Several files are read and analysed at the same time, because mostly the drive is waited for.
    /// Their results are stored one after the other and in the order of the scan.
    /// </summary>
    private async Task ImportAllAsync(
        ImportJob job, IReadOnlyList<ScanItem> items, HashSet<string> known, Dictionary<string, string> seen,
        CancellationToken cancellationToken)
    {
        var parallelism = processing.Value.ImportWorkers;
        var reading = new Queue<Task<Prepared>>(parallelism);
        try
        {
            foreach (var item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (job.Cancellation.IsCancellationRequested)
                {
                    // Nothing new is started; the files that are being read are stored below.
                    break;
                }

                if (item.Problem is not null)
                {
                    job.Add(item.RelativePath, ImportOutcome.Failed, item.Problem);
                    LogFailed(item.RelativePath, item.Problem.Code);
                    continue;
                }

                if (known.Contains(item.RelativePath))
                {
                    job.Add(item.RelativePath, ImportOutcome.Skipped, new Localized("alreadyInLibrary", ErrorArgs.From(null)));
                    continue;
                }

                if (reading.Count == parallelism)
                {
                    await StoreAsync(job, await reading.Dequeue(), seen, cancellationToken);
                }

                var path = item.RelativePath;
                reading.Enqueue(Task.Run(() => PrepareAsync(job.RootKey, path, cancellationToken), cancellationToken));
            }

            while (reading.Count > 0)
            {
                await StoreAsync(job, await reading.Dequeue(), seen, cancellationToken);
            }
        }
        finally
        {
            // After a cancellation nothing may go on reading in the background.
            await Task.WhenAll((IEnumerable<Task>)reading).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>
    /// Entries of this folder whose file is gone from the file system are removed from the library. The file system
    /// is asked directly, so that files which only this run's filters skipped are kept. If the folder shows no file at
    /// all it is more likely a drive that is not connected than a folder that was emptied, so nothing is removed then.
    /// </summary>
    private async Task RemoveMissingAsync(ImportJob job, IReadOnlyList<ScanItem> items, CancellationToken cancellationToken)
    {
        var prefix = job.Folder.Length == 0 ? string.Empty : job.Folder.TrimEnd('/') + "/";
        var scanned = items.Select(i => i.RelativePath).ToHashSet(StringComparer.Ordinal);
        var candidates = (await repository.ListEntriesAsync(job.OwnerId, job.RootKey, cancellationToken))
            .Where(e => e.RelativePath.StartsWith(prefix, StringComparison.Ordinal) && !scanned.Contains(e.RelativePath))
            .ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        if (!items.Any(i => i.Problem is null))
        {
            job.SetNotice(new Localized("emptyFolderKept", ErrorArgs.From(new { count = candidates.Count })));
            return;
        }

        foreach (var (id, path) in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Exists(job.RootKey, path))
            {
                continue;
            }

            try
            {
                if (!job.DryRun)
                {
                    await RemoveAsync(job.OwnerId, id, cancellationToken);
                }

                job.Add(path, ImportOutcome.Removed, new Localized("fileGoneShort", ErrorArgs.From(null)));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
#pragma warning disable CA1031 // One entry must not stop the others.
            catch (Exception exception)
            {
                ReportFailure(job, path, exception);
            }
#pragma warning restore CA1031
            finally
            {
                repository.DiscardTracked();
            }
        }
    }

    /// <summary>Whether the file is there. A file that cannot be read is not reported as gone.</summary>
    private bool Exists(string rootKey, string path)
    {
        try
        {
            using var stream = storage.OpenRead(rootKey, path);
            return stream is not null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private async Task RemoveAsync(Guid ownerId, Guid id, CancellationToken cancellationToken)
    {
        if (await repository.FindAsync(ownerId, id, cancellationToken) is not { } file)
        {
            return;
        }

        repository.Remove(file);
        await repository.SaveAsync(cancellationToken);
        thumbnails.Delete(file.Id);
    }

    /// <summary>The part that only reads; it must not touch the database.</summary>
    private async Task<Prepared> PrepareAsync(string rootKey, string path, CancellationToken cancellationToken)
    {
        try
        {
            if (path.Length > MaximumPathLength)
            {
                throw new AppException(ErrorKind.Invalid, "pathTooLong", "Der Pfad ist zu lang.");
            }

            var extension = Path.GetExtension(path);
            var parser = parsers.First(p => string.Equals(p.Extension, extension, StringComparison.OrdinalIgnoreCase));

            await using var file = storage.OpenRead(rootKey, path)
                ?? throw new AppException(ErrorKind.NotFound, "fileGone", "Die Datei ist nicht mehr vorhanden.");
            if (file.Length > options.Value.MaximumUploadBytes)
            {
                throw new AppException(ErrorKind.Invalid, "fileTooLarge", "Die Datei ist größer als erlaubt (MAX_UPLOAD_MB).");
            }

            // Files are fetched once and then handled in memory, as far as the budget allows; only
            // huge ones are read twice.
            var fits = file.Length <= Math.Min(MaximumBufferedBytes, memory.Capacity);
            using var reserved = await memory.ReserveAsync(fits ? file.Length : 0, cancellationToken);
            using var buffered = fits ? new MemoryStream((int)file.Length) : null;
            var content = file;
            if (buffered is not null)
            {
                await file.CopyToAsync(buffered, cancellationToken);
                buffered.Position = 0;
                content = buffered;
            }

            var size = content.Length;
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(content, cancellationToken));
            content.Position = 0;
            var info = await parser.ParseAsync(content, cancellationToken);
            return new Prepared(path, parser.Format, size, hash, info, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // One broken file must not stop the import.
        catch (Exception exception)
        {
            return new Prepared(path, default, 0, string.Empty, null, exception);
        }
#pragma warning restore CA1031
    }

    private async Task StoreAsync(
        ImportJob job, Prepared prepared, Dictionary<string, string> seen, CancellationToken cancellationToken)
    {
        var (path, format, size, hash, info, failure) = prepared;
        job.SetCurrent(path);
        if (failure is not null)
        {
            ReportFailure(job, path, failure);
            return;
        }

        try
        {
            var duplicateOf = seen.GetValueOrDefault(hash)
                ?? (await repository.FindByHashAsync(job.OwnerId, hash, cancellationToken))
                    .Select(LibraryService.DisplayPath).FirstOrDefault();
            if (duplicateOf is not null && job.Settings.Duplicates == DuplicateHandling.Skip)
            {
                job.Add(path, ImportOutcome.Duplicate, new Localized("duplicateSkipped", ErrorArgs.From(new { path = duplicateOf })));
                return;
            }

            if (!job.DryRun)
            {
                await AddAsync(job, path, format, size, hash, info!, duplicateOf is not null, cancellationToken);
            }

            seen.TryAdd(hash, path);
            if (duplicateOf is null)
            {
                job.Add(path, ImportOutcome.Imported);
            }
            else
            {
                job.Add(path, ImportOutcome.Duplicate, new Localized("duplicateMarked", ErrorArgs.From(new { path = duplicateOf })));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // One broken file must not stop the import.
        catch (Exception exception)
        {
            ReportFailure(job, path, exception);
        }
#pragma warning restore CA1031
        finally
        {
            repository.DiscardTracked();
        }
    }

    private void ReportFailure(ImportJob job, string path, Exception exception)
    {
        var reason = exception switch
        {
            AppException app => new Localized(app.Code, app.Args),
            InvalidModelException model => model.Reason,
            UnauthorizedAccessException => new Localized("noReadAccess", ErrorArgs.From(null)),
            IOException => new Localized("unreadable", ErrorArgs.From(null)),
            _ => new Localized("unexpected", ErrorArgs.From(null)),
        };
        job.Add(path, ImportOutcome.Failed, reason);
        LogFileError(exception, path);
    }

    private async Task AddAsync(
        ImportJob job, string path, ModelFormat format, long size, string hash, ModelInfo info, bool isDuplicate,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var name = Path.GetFileNameWithoutExtension(path[(path.LastIndexOf('/') + 1)..]);
        var file = new LibraryFile
        {
            OwnerId = job.OwnerId,
            RootKey = job.RootKey,
            RelativePath = path,
            Format = format,
            SizeBytes = size,
            Sha256 = hash,
            Name = name.Length > 200 ? name[..200] : name,
            CategoryId = job.Settings.CategoryId,
            TriangleCount = info.TriangleCount,
            PrintSeconds = info.PrintSeconds,
            Dimensions = info.Dimensions,
            Metadata = info.Metadata,
            PrintSettings = info.PrintSettings,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        string[] tags = isDuplicate
            ? [.. job.Settings.Tags.Append(ImportSettings.DuplicateTag).Distinct(StringComparer.OrdinalIgnoreCase)]
            : [.. job.Settings.Tags];
        file.Tags.AddRange(await repository.GetOrCreateTagsAsync(job.OwnerId, tags, cancellationToken));

        if (info.ThumbnailPng is { } png && LibraryService.IsAcceptableThumbnail(png))
        {
            await thumbnails.SaveAsync(file.Id, png, cancellationToken);
            file.ThumbnailVersion = Guid.NewGuid().ToString("N");
        }

        try
        {
            repository.Add(file);
            await repository.SaveAsync(cancellationToken);
        }
        catch
        {
            thumbnails.Delete(file.Id);
            throw;
        }
    }

    private async Task SaveSourceAsync(ImportJob job, CancellationToken cancellationToken)
    {
        var previous = (await store.ListSourcesAsync(job.OwnerId, cancellationToken))
            .FirstOrDefault(s => s.RootKey == job.RootKey && s.Folder == job.Folder);
        await store.SaveSourceAsync(
            new ImportSource
            {
                OwnerId = job.OwnerId,
                RootKey = job.RootKey,
                Folder = job.Folder,
                Settings = job.Settings,
                RescanEnabled = job.Rescan ?? previous?.RescanEnabled ?? false,
                LastRunUtc = time.GetUtcNow().UtcDateTime,
            },
            cancellationToken);
    }

    [LoggerMessage(LogLevel.Warning, "Import failed for {Path}: {Reason}")]
    private partial void LogFailed(string path, string reason);

    [LoggerMessage(LogLevel.Warning, "Import failed for {Path}")]
    private partial void LogFileError(Exception exception, string path);

    [LoggerMessage(LogLevel.Error, "Import job {JobId} failed")]
    private partial void LogJobFailed(Exception exception, Guid jobId);
}
