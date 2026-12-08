using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Library;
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
    ILogger<ImportRunner> logger)
{
    private const int MaximumPathLength = 600;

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
            var root = layout.ImportRoots.FirstOrDefault(r => r.Key == job.RootKey);
            if (root is null || !(await store.ListGrantsAsync(job.OwnerId, cancellationToken)).Contains(job.RootKey))
            {
                job.Finish(ImportJobState.Failed, "Für diese Import-Wurzel besteht keine Freigabe.");
                return;
            }

            var extensions = parsers.Select(p => p.Extension).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var items = scanner.Scan(root, job.Folder, job.Settings, extensions, cancellationToken);
            job.SetFound(items.Count(i => i.Problem is null));

            var known = (await repository.ListPathsAsync(job.OwnerId, cancellationToken))
                .Where(p => p.RootKey == root.Key)
                .Select(p => p.RelativePath)
                .ToHashSet(StringComparer.Ordinal);

            // Duplicates among the files of this run, which a dry run does not find in the database.
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (item.Problem is not null)
                {
                    job.Add(item.RelativePath, ImportOutcome.Failed, item.Problem);
                    LogFailed(item.RelativePath, item.Problem);
                    continue;
                }

                job.SetCurrent(item.RelativePath);
                if (known.Contains(item.RelativePath))
                {
                    job.Add(item.RelativePath, ImportOutcome.Skipped, "bereits in der Bibliothek");
                    continue;
                }

                await ImportFileAsync(job, item.RelativePath, seen, cancellationToken);
            }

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
            job.Finish(ImportJobState.Failed, exception.Message);
        }
#pragma warning disable CA1031 // The job reports the failure, the worker goes on with the next one.
        catch (Exception exception)
        {
            LogJobFailed(exception, job.Id);
            job.Finish(ImportJobState.Failed, "Der Import ist unerwartet abgebrochen. Details stehen im Log.");
        }
#pragma warning restore CA1031
    }

    private async Task ImportFileAsync(
        ImportJob job, string path, Dictionary<string, string> seen, CancellationToken cancellationToken)
    {
        try
        {
            if (path.Length > MaximumPathLength)
            {
                throw new AppException(ErrorKind.Invalid, "Der Pfad ist zu lang.");
            }

            var extension = Path.GetExtension(path);
            var parser = parsers.First(p => string.Equals(p.Extension, extension, StringComparison.OrdinalIgnoreCase));

            await using var content = storage.OpenRead(job.RootKey, path)
                ?? throw new AppException(ErrorKind.NotFound, "Die Datei ist nicht mehr vorhanden.");
            if (content.Length > options.Value.MaximumUploadBytes)
            {
                throw new AppException(ErrorKind.Invalid, "Die Datei ist größer als erlaubt (MAX_UPLOAD_MB).");
            }

            var size = content.Length;
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(content, cancellationToken));

            var duplicateOf = seen.GetValueOrDefault(hash)
                ?? (await repository.FindByHashAsync(job.OwnerId, hash, cancellationToken))
                    .Select(LibraryService.DisplayPath).FirstOrDefault();
            if (duplicateOf is not null && job.Settings.Duplicates == DuplicateHandling.Skip)
            {
                job.Add(path, ImportOutcome.Duplicate, $"gleicher Inhalt wie {duplicateOf}, nicht importiert");
                return;
            }

            content.Position = 0;
            var info = await parser.ParseAsync(content, cancellationToken);
            if (!job.DryRun)
            {
                await AddAsync(job, path, parser.Format, size, hash, info, duplicateOf is not null, cancellationToken);
            }

            seen.TryAdd(hash, path);
            if (duplicateOf is null)
            {
                job.Add(path, ImportOutcome.Imported);
            }
            else
            {
                job.Add(path, ImportOutcome.Duplicate, $"gleicher Inhalt wie {duplicateOf}, als Duplikat markiert");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // One broken file must not stop the import.
        catch (Exception exception)
        {
            var reason = exception switch
            {
                AppException or InvalidModelException => exception.Message,
                UnauthorizedAccessException => "Keine Leseberechtigung.",
                IOException => "Die Datei konnte nicht gelesen werden.",
                _ => "Unerwarteter Fehler, Details im Log.",
            };
            job.Add(path, ImportOutcome.Failed, reason);
            LogFileError(exception, path);
        }
#pragma warning restore CA1031
        finally
        {
            repository.DiscardTracked();
        }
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
