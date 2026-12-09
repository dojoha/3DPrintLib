using PrintLib.Application.Common;
using PrintLib.Application.Storage;
using PrintLib.Domain.Import;

namespace PrintLib.Application.Import;

/// <summary>A found model file, or a place that could not be read.</summary>
/// <param name="RelativePath">Relative to the root, separated by '/'.</param>
public sealed record ScanItem(string RelativePath, Localized? Problem = null);

public interface IDirectoryScanner
{
    /// <param name="extensions">Allowed file extensions, lower case with dot.</param>
    IReadOnlyList<ScanItem> Scan(
        StorageRoot root, string folder, ImportSettings settings, IReadOnlySet<string> extensions, CancellationToken cancellationToken);

    /// <summary>Names of the direct subfolders, without hidden ones and links.</summary>
    IReadOnlyList<string> ListFolders(StorageRoot root, string folder);
}

public interface IImportStore
{
    Task<IReadOnlyList<string>> ListGrantsAsync(Guid userId, CancellationToken cancellationToken);

    Task SetGrantsAsync(Guid userId, IReadOnlyList<string> rootKeys, CancellationToken cancellationToken);

    Task<IReadOnlyList<ImportSource>> ListSourcesAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>Sources of all users with rescan enabled that were last scanned before the given time.</summary>
    Task<IReadOnlyList<ImportSource>> ListDueSourcesAsync(DateTime beforeUtc, CancellationToken cancellationToken);

    /// <summary>Inserts the source or updates the one of the same owner, root and folder.</summary>
    Task SaveSourceAsync(ImportSource source, CancellationToken cancellationToken);

    Task RemoveSourceAsync(Guid ownerId, Guid id, CancellationToken cancellationToken);
}
