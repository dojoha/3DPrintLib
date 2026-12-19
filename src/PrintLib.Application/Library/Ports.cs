using PrintLib.Domain.Library;

namespace PrintLib.Application.Library;

public sealed record FileQuery(
    string? Search = null,
    Guid? CategoryId = null,
    IReadOnlyList<string>? Tags = null,
    ModelFormat? Format = null,
    FileStatus? Status = null,
    string? Folder = null,
    string? Root = null,
    bool Direct = false,
    bool WithoutCategory = false,
    bool WithoutTags = false,
    ModelStage? Stage = null,
    bool? Favorite = null,
    bool? WantToPrint = null,
    bool NeverPrinted = false,
    string? Material = null,
    double? MaxPrintHours = null,
    int? BedX = null,
    int? BedY = null,
    int? BedZ = null,
    int Page = 1,
    int PageSize = 48);

/// <summary>Counts for the tree view. A file with several tags is counted in each of them.</summary>
public sealed record FileGroups(
    IReadOnlyList<(Guid Id, string Name, int Files)> Categories,
    int WithoutCategory,
    IReadOnlyList<(string Name, int Files)> Tags,
    int WithoutTags);

/// <summary>A root with the folders that contain own files, including their parents.</summary>
public sealed record FolderSource(string Root, IReadOnlyList<string> Folders);

public sealed record Page<T>(IReadOnlyList<T> Items, int Total);

/// <summary>All queries are restricted to one owner.</summary>
public interface ILibraryRepository
{
    /// <param name="folderPrefix">Stored path prefix including the trailing '/', or null.</param>
    Task<Page<LibraryFile>> SearchAsync(Guid ownerId, FileQuery query, string? folderPrefix, CancellationToken cancellationToken);

    Task<LibraryFile?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken);

    /// <summary>All files of these groups of versions (tracked, so that they can be changed).</summary>
    Task<IReadOnlyList<LibraryFile>> ListVersionGroupsAsync(Guid ownerId, IReadOnlyCollection<Guid> groupIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<LibraryFile>> FindByHashAsync(Guid ownerId, string sha256, CancellationToken cancellationToken);

    Task<IReadOnlyList<(string RootKey, string RelativePath)>> ListPathsAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>The ids and paths of all files of one storage root.</summary>
    Task<IReadOnlyList<(Guid Id, string RelativePath)>> ListEntriesAsync(Guid ownerId, string rootKey, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListIdsAsync(Guid ownerId, CancellationToken cancellationToken);

    void Add(LibraryFile file);

    void Remove(LibraryFile file);

    /// <summary>Returns existing tags of these names and creates the missing ones.</summary>
    Task<IReadOnlyList<Tag>> GetOrCreateTagsAsync(Guid ownerId, IReadOnlyList<string> names, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> ListTagsAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>All categories of the user with the number of files in them.</summary>
    Task<IReadOnlyList<(Guid Id, string Name, int Files)>> ListCategoryUsageAsync(Guid ownerId, CancellationToken cancellationToken);

    Task<int> CountWithoutCategoryAsync(Guid ownerId, CancellationToken cancellationToken);

    Task<int> CountWithoutTagsAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>All tags of the user with the number of files that carry them.</summary>
    Task<IReadOnlyList<(string Name, int Files)>> ListTagUsageAsync(Guid ownerId, CancellationToken cancellationToken);

    Task<Tag?> FindTagAsync(Guid ownerId, string name, CancellationToken cancellationToken);

    Task<IReadOnlyList<LibraryFile>> FindFilesWithTagAsync(Guid ownerId, Guid tagId, CancellationToken cancellationToken);

    void Remove(Tag tag);

    Task<IReadOnlyList<Category>> ListCategoriesAsync(Guid ownerId, CancellationToken cancellationToken);

    void Add(Category category);

    void Remove(Category category);

    Task SaveAsync(CancellationToken cancellationToken);

    /// <summary>Forgets loaded and unsaved entities; used between the files of a long running job.</summary>
    void DiscardTracked();
}

/// <summary>A file that was received but not yet given its final name. Disposing removes it unless committed.</summary>
public interface IStagedFile : IAsyncDisposable
{
    long Length { get; }

    string Sha256 { get; }

    Stream OpenRead();

    /// <summary>Moves the file into the folder without overwriting and returns the relative path used.</summary>
    string Commit(string folder, string fileName);
}

/// <summary>File system access below a storage root. Paths are relative and already validated.</summary>
public interface IFileStorage
{
    Task<IStagedFile> StageAsync(string rootKey, string userFolder, Stream content, long maximumBytes, CancellationToken cancellationToken);

    /// <summary>Returns null if the file does not exist.</summary>
    Stream? OpenRead(string rootKey, string relativePath);

    /// <summary>Moves without overwriting and returns the relative path used.</summary>
    string Move(string rootKey, string relativePath, string targetFolder, string fileName);

    void Delete(string rootKey, string relativePath);

    bool IsWritable(string rootKey);

    bool FolderExists(string rootKey, string relativePath);

    /// <summary>Removes the folder with everything in it; a folder that does not exist is ignored.</summary>
    void DeleteFolder(string rootKey, string relativePath);
}

public interface IThumbnailStore
{
    Task SaveAsync(Guid fileId, byte[] png, CancellationToken cancellationToken);

    Stream? OpenRead(Guid fileId);

    void Delete(Guid fileId);
}
