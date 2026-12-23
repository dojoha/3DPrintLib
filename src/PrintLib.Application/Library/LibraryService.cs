using System.Buffers.Binary;
using FluentValidation;
using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Import;
using PrintLib.Application.Storage;
using PrintLib.Domain.Library;

namespace PrintLib.Application.Library;

/// <summary>Either the stored file, or the files that already have the same content.</summary>
public sealed record UploadResult(LibraryFile? File, IReadOnlyList<LibraryFile> Duplicates);

public sealed class LibraryService(
    ILibraryRepository repository,
    IFileStorage storage,
    IImportStore imports,
    IThumbnailStore thumbnails,
    IEnumerable<IModelFileParser> parsers,
    ICurrentUser currentUser,
    TimeProvider time,
    IOptions<LibraryOptions> options,
    IValidator<UpdateFileRequest> updateValidator,
    IValidator<CategoryRequest> categoryValidator)
{
    public const int MaximumThumbnailBytes = 2 * 1024 * 1024;
    private const int MaximumThumbnailEdge = 2048;
    private const int MaximumTagLength = 50;
    private const int MaximumTagsPerFile = 30;

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private Guid Owner => currentUser.Id;

    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    /// <summary>The path as the owner sees it: library paths without the user folder.</summary>
    public static string DisplayPath(LibraryFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return DisplayPath(file.OwnerId, file.RootKey, file.RelativePath);
    }

    public async Task<UploadResult> UploadAsync(
        Stream content, string fileName, string? folder, bool allowDuplicate, CancellationToken cancellationToken)
    {
        var name = LibraryPath.FileName(fileName);
        var targetFolder = LibraryPath.Folder(folder);
        var extension = Path.GetExtension(name).ToLowerInvariant();
        var parser = parsers.FirstOrDefault(p => p.Extension == extension)
            ?? throw new AppException(ErrorKind.Invalid, "formatUnsupported", $"Das Format '{extension}' wird nicht unterstützt.", new { extension });

        await using var staged = await storage.StageAsync(
            StorageRoot.LibraryKey, targetFolder, content, options.Value.MaximumUploadBytes, cancellationToken);

        var duplicates = await repository.FindByHashAsync(Owner, staged.Sha256, cancellationToken);
        if (duplicates.Count > 0 && !allowDuplicate)
        {
            return new UploadResult(null, duplicates);
        }

        ModelInfo info;
        await using (var stream = staged.OpenRead())
        {
            try
            {
                info = await parser.ParseAsync(stream, cancellationToken);
            }
            catch (InvalidModelException exception)
            {
                throw new AppException(ErrorKind.Invalid, "modelInvalid", $"{name}: {exception.Message}", new { name, reason = exception.Reason });
            }
        }

        var now = UtcNow;
        var displayName = Path.GetFileNameWithoutExtension(name);
        var file = new LibraryFile
        {
            OwnerId = Owner,
            RootKey = StorageRoot.LibraryKey,
            RelativePath = staged.Commit(targetFolder, name),
            Format = parser.Format,
            SizeBytes = staged.Length,
            Sha256 = staged.Sha256,
            Name = displayName.Length > 200 ? displayName[..200] : displayName,
            TriangleCount = info.TriangleCount,
            PrintSeconds = info.PrintSeconds,
            Dimensions = info.Dimensions,
            Metadata = info.Metadata,
            PrintSettings = info.PrintSettings,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        try
        {
            if (info.ThumbnailPng is { } png && IsAcceptableThumbnail(png))
            {
                await thumbnails.SaveAsync(file.Id, png, cancellationToken);
                file.ThumbnailVersion = NewVersion();
            }

            repository.Add(file);
            await repository.SaveAsync(cancellationToken);
        }
        catch
        {
            // Without a database entry the file would be unreachable.
            storage.Delete(file.RootKey, file.RelativePath);
            thumbnails.Delete(file.Id);
            throw;
        }

        return new UploadResult(file, duplicates);
    }

    public Task<Page<LibraryFile>> SearchAsync(FileQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var checkedQuery = query with { Page = Math.Max(1, query.Page), PageSize = Math.Clamp(query.PageSize, 1, 200) };
        // Folders lie directly below their root; all users share the model folder, the entries tell whose files they are.
        string? prefix = null;
        if (!string.IsNullOrEmpty(query.Folder))
        {
            var inImportRoot = query.Root is not null && query.Root != StorageRoot.LibraryKey;
            prefix = $"{(inImportRoot ? query.Folder.Trim('/') : LibraryPath.Folder(query.Folder))}/";
            checkedQuery = checkedQuery with { Root = query.Root ?? StorageRoot.LibraryKey };
        }
        else if (query.Direct && query.Root is not null)
        {
            // The files directly in the root itself.
            prefix = string.Empty;
        }
        return repository.SearchAsync(Owner, checkedQuery, prefix, cancellationToken);
    }

    public async Task<LibraryFile> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.FindAsync(Owner, id, cancellationToken)
        ?? throw new AppException(ErrorKind.NotFound, "fileNotFound", "Datei nicht gefunden.");

    /// <summary>All folders of one root that contain own files, including their parents.</summary>
    public async Task<IReadOnlyList<string>> ListFoldersAsync(string? root, CancellationToken cancellationToken)
    {
        var wanted = root ?? StorageRoot.LibraryKey;
        return Folders(wanted, await repository.ListPathsAsync(Owner, cancellationToken));
    }

    /// <summary>The directory tree of the own files; the library itself is always part of it.</summary>
    public async Task<IReadOnlyList<FolderSource>> ListTreeAsync(CancellationToken cancellationToken)
    {
        var paths = await repository.ListPathsAsync(Owner, cancellationToken);
        return [.. paths.Select(p => p.RootKey)
            .Append(StorageRoot.LibraryKey)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(root => root != StorageRoot.LibraryKey)
            .ThenBy(root => root, StringComparer.OrdinalIgnoreCase)
            .Select(root => new FolderSource(root, Folders(root, paths)))];
    }

    public async Task<LibraryFile> UpdateAsync(Guid id, UpdateFileRequest request, CancellationToken cancellationToken)
    {
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);
        var file = await GetAsync(id, cancellationToken);

        if (request.CategoryId is { } categoryId
            && (await repository.ListCategoriesAsync(Owner, cancellationToken)).All(c => c.Id != categoryId))
        {
            throw new AppException(ErrorKind.Invalid, "categoryUnknown", "Die Kategorie gibt es nicht.");
        }

        var tagNames = (request.Tags ?? [])
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var tags = await repository.GetOrCreateTagsAsync(Owner, tagNames, cancellationToken);

        file.Name = request.Name.Trim();
        file.Description = request.Description ?? string.Empty;
        file.Notes = request.Notes ?? string.Empty;
        file.CategoryId = request.CategoryId;
        file.Links = [.. request.Links ?? []];
        file.Author = request.Author?.Trim() ?? string.Empty;
        file.SourceUrl = request.SourceUrl?.Trim() ?? string.Empty;
        file.License = request.License?.Trim() ?? string.Empty;
        file.PrintSettings = request.PrintSettings ?? new PrintSettings();
        file.Tags.Clear();
        file.Tags.AddRange(tags);
        file.UpdatedAtUtc = UtcNow;
        await repository.SaveAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    /// <summary>Other files of the same folder with the same name ("halter.stl", "halter.gcode", "halter.gcode.3mf").</summary>
    public async Task<IReadOnlyList<LibraryFile>> ListRelatedAsync(Guid id, CancellationToken cancellationToken)
    {
        var file = await GetAsync(id, cancellationToken);
        if (file.ProjectId is not null)
        {
            // The files of a project are shown together on its page.
            return [];
        }

        var split = file.RelativePath.LastIndexOf('/');
        var neighbours = await repository.SearchAsync(
            Owner,
            new FileQuery(Root: file.RootKey, Direct: true, PageSize: 500),
            split < 0 ? string.Empty : file.RelativePath[..(split + 1)],
            cancellationToken);
        var stem = RelatedStem(file.RelativePath);
        return [.. neighbours.Items.Where(f => f.Id != file.Id && RelatedStem(f.RelativePath) == stem)];
    }

    private static string RelatedStem(string path)
    {
        var stem = Stem(path).ToLowerInvariant();
        return stem.EndsWith(".gcode", StringComparison.Ordinal) ? stem[..^".gcode".Length] : stem;
    }

    /// <summary>The versions of a part, including the file itself; empty if it has no group.</summary>
    public async Task<IReadOnlyList<LibraryFile>> ListVersionsAsync(Guid id, CancellationToken cancellationToken)
    {
        var file = await GetAsync(id, cancellationToken);
        return file.VersionGroupId is { } group
            ? await repository.ListVersionGroupsAsync(Owner, [group], cancellationToken)
            : [];
    }

    public async Task<IReadOnlyList<LibraryFile>> GroupVersionsAsync(GroupVersionsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var ids = request.Ids.Distinct().ToList();
        if (ids.Count is < 2 or > 50)
        {
            throw new AppException(ErrorKind.Invalid, "versionsSelection", "Bitte 2 bis 50 Dateien auswählen.");
        }

        var files = new List<LibraryFile>();
        foreach (var id in ids)
        {
            files.Add(await GetAsync(id, cancellationToken));
        }

        // Groups of the selected files are merged: everything of them joins the first group.
        var groups = files.Where(f => f.VersionGroupId is not null).Select(f => f.VersionGroupId!.Value).Distinct().ToList();
        var target = groups.Count > 0 ? groups[0] : Guid.CreateVersion7();
        var members = groups.Count > 0 ? await repository.ListVersionGroupsAsync(Owner, groups, cancellationToken) : [];
        var now = UtcNow;
        foreach (var file in files.Concat(members).DistinctBy(f => f.Id))
        {
            file.VersionGroupId = target;
            file.UpdatedAtUtc = now;
        }

        await repository.SaveAsync(cancellationToken);
        return await repository.ListVersionGroupsAsync(Owner, [target], cancellationToken);
    }

    public async Task<LibraryFile> SetVersionLabelAsync(Guid id, VersionLabelRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var label = request.Label?.Trim() ?? string.Empty;
        if (label.Length > 50)
        {
            throw new AppException(ErrorKind.Invalid, "versionLabelTooLong", "Die Bezeichnung darf höchstens 50 Zeichen haben.", new { max = 50 });
        }

        var file = await GetAsync(id, cancellationToken);
        file.VersionLabel = label;
        file.UpdatedAtUtc = UtcNow;
        await repository.SaveAsync(cancellationToken);
        return file;
    }

    /// <summary>Takes the file out of its group; a group of one file is dissolved.</summary>
    public async Task LeaveVersionGroupAsync(Guid id, CancellationToken cancellationToken)
    {
        var file = await GetAsync(id, cancellationToken);
        if (file.VersionGroupId is not { } group)
        {
            return;
        }

        var members = await repository.ListVersionGroupsAsync(Owner, [group], cancellationToken);
        var now = UtcNow;
        foreach (var member in members.Where(m => m.Id == id || members.Count <= 2))
        {
            member.VersionGroupId = null;
            member.VersionLabel = string.Empty;
            member.UpdatedAtUtc = now;
        }

        await repository.SaveAsync(cancellationToken);
    }

    public async Task<LibraryFile> SetMarksAsync(Guid id, MarksRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.IsDefined(request.Stage))
        {
            throw new AppException(ErrorKind.Invalid, "stageUnknown", "Diesen Stand gibt es nicht.");
        }

        var file = await GetAsync(id, cancellationToken);
        file.Stage = request.Stage;
        file.IsFavorite = request.IsFavorite;
        file.WantToPrint = request.WantToPrint;
        file.UpdatedAtUtc = UtcNow;
        await repository.SaveAsync(cancellationToken);
        return file;
    }

    /// <summary>Gives all the given files a category and/or more tags. Returns the number of changed files.</summary>
    public async Task<int> AssignAsync(AssignRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var ids = request.Ids.Distinct().ToList();
        if (ids.Count is 0 or > Archive.MaximumFiles)
        {
            throw new AppException(ErrorKind.Invalid, "selectionSize", $"Bitte 1 bis {Archive.MaximumFiles} Dateien auswählen.", new { max = Archive.MaximumFiles });
        }

        var tagNames = (request.AddTags ?? [])
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (tagNames.Any(t => t.Length > MaximumTagLength))
        {
            throw new AppException(ErrorKind.Invalid, "tagTooLong", $"Ein Tag darf höchstens {MaximumTagLength} Zeichen haben.", new { max = MaximumTagLength });
        }

        if (!request.SetCategory && tagNames.Count == 0)
        {
            throw new AppException(ErrorKind.Invalid, "assignNothing", "Bitte eine Kategorie oder Tags angeben.");
        }

        if (request.SetCategory && request.CategoryId is { } category
            && (await repository.ListCategoriesAsync(Owner, cancellationToken)).All(c => c.Id != category))
        {
            throw new AppException(ErrorKind.Invalid, "categoryUnknown", "Die Kategorie gibt es nicht.");
        }

        var files = new List<LibraryFile>();
        foreach (var id in ids)
        {
            files.Add(await GetAsync(id, cancellationToken));
        }

        var tags = await repository.GetOrCreateTagsAsync(Owner, tagNames, cancellationToken);
        foreach (var file in files)
        {
            var missing = tags.Where(t => file.Tags.All(x => x.Id != t.Id)).ToList();
            if (file.Tags.Count + missing.Count > MaximumTagsPerFile)
            {
                throw new AppException(ErrorKind.Invalid, "tooManyTags", $"\"{file.Name}\" bekäme mehr als {MaximumTagsPerFile} Tags.", new { name = file.Name, max = MaximumTagsPerFile });
            }
        }

        var now = UtcNow;
        foreach (var file in files)
        {
            if (request.SetCategory)
            {
                file.CategoryId = request.CategoryId;
            }

            file.Tags.AddRange(tags.Where(t => file.Tags.All(x => x.Id != t.Id)));
            file.UpdatedAtUtc = now;
        }

        await repository.SaveAsync(cancellationToken);
        return files.Count;
    }

    public async Task<LibraryFile> MoveAsync(Guid id, MoveFileRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var file = await GetAsync(id, cancellationToken);
        EnsureNotInProject(file);
        if (!storage.IsWritable(file.RootKey))
        {
            throw new AppException(ErrorKind.Forbidden, "readOnlyRoot", "Dieses Verzeichnis ist nur lesbar.");
        }

        if (file.RootKey != StorageRoot.LibraryKey
            && !(await imports.ListGrantsAsync(Owner, cancellationToken)).Contains(file.RootKey))
        {
            throw new AppException(ErrorKind.Forbidden, "rootNoLongerShared", "Für dieses Modell-Verzeichnis besteht keine Freigabe mehr.");
        }

        var name = LibraryPath.FileName(WithExtension(request.FileName, Path.GetExtension(file.RelativePath)));

        var folder = LibraryPath.Folder(request.Folder);

        var previous = file.RelativePath;
        if (previous == LibraryPath.Combine(folder, name))
        {
            return file;
        }

        // A display name that was taken from the file name follows it; a chosen one stays.
        var previousName = file.Name;
        var followsFileName = previousName == Stem(previous);
        file.RelativePath = storage.Move(file.RootKey, previous, folder, name);
        if (followsFileName)
        {
            file.Name = Stem(file.RelativePath);
        }

        file.UpdatedAtUtc = UtcNow;
        try
        {
            // Not cancellable: the file has already moved.
            await repository.SaveAsync(CancellationToken.None);
        }
        catch
        {
            var split = previous.LastIndexOf('/');
            file.Name = previousName;
            storage.Move(file.RootKey, file.RelativePath, split < 0 ? string.Empty : previous[..split], previous[(split + 1)..]);
            throw;
        }

        return file;
    }

    /// <summary>Removes the entry. The file is only deleted on request and only inside the model folder, for everybody.</summary>
    public async Task DeleteAsync(Guid id, bool deleteFile, CancellationToken cancellationToken)
    {
        var file = await GetAsync(id, cancellationToken);
        EnsureNotInProject(file);
        if (deleteFile && file.RootKey != StorageRoot.LibraryKey)
        {
            throw new AppException(ErrorKind.Forbidden, "deleteOutsideLibrary", "Dateien außerhalb der Bibliothek werden nicht gelöscht.");
        }

        repository.Remove(file);
        await repository.SaveAsync(cancellationToken);
        thumbnails.Delete(file.Id);
        if (deleteFile)
        {
            storage.Delete(file.RootKey, file.RelativePath);
        }
    }

    /// <summary>Resolves the files for a download archive; only files of the current user are found.</summary>
    public async Task<IReadOnlyList<ArchiveEntry>> PrepareArchiveAsync(
        IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var wanted = ids.Distinct().ToList();
        if (wanted.Count == 0 || wanted.Count > Archive.MaximumFiles)
        {
            throw new AppException(ErrorKind.Invalid, "selectionSize", $"Bitte 1 bis {Archive.MaximumFiles} Dateien auswählen.", new { max = Archive.MaximumFiles });
        }

        var files = new List<LibraryFile>();
        foreach (var id in wanted)
        {
            files.Add(await GetAsync(id, cancellationToken));
        }

        var names = Archive.UniqueNames(files.Select(f => f.RelativePath[(f.RelativePath.LastIndexOf('/') + 1)..]));
        return [.. files.Select((f, i) => new ArchiveEntry(f.RootKey, f.RelativePath, names[i]))];
    }

    /// <summary>The file for the slicer: only models (STL, 3MF), the name keeps its extension so the slicer knows the type.</summary>
    public async Task<ArchiveEntry> PrepareSlicerOpenAsync(Guid id, CancellationToken cancellationToken)
    {
        var file = await GetAsync(id, cancellationToken);
        return file.Format is ModelFormat.Gcode or ModelFormat.Scad
            ? throw new AppException(ErrorKind.Invalid, "orcaOnlyModels", "In OrcaSlicer öffnen geht nur mit STL- und 3MF-Dateien.")
            : new ArchiveEntry(file.RootKey, file.RelativePath, file.RelativePath[(file.RelativePath.LastIndexOf('/') + 1)..]);
    }

    public async Task<(Stream Content, string FileName)> OpenContentAsync(Guid id, CancellationToken cancellationToken)
    {
        var file = await GetAsync(id, cancellationToken);
        var stream = storage.OpenRead(file.RootKey, file.RelativePath)
            ?? throw new AppException(ErrorKind.NotFound, "fileGone", "Die Datei ist nicht mehr vorhanden.");
        return (stream, file.RelativePath[(file.RelativePath.LastIndexOf('/') + 1)..]);
    }

    public async Task<(Stream Content, string Version)?> OpenThumbnailAsync(Guid id, CancellationToken cancellationToken)
    {
        var file = await GetAsync(id, cancellationToken);
        return file.ThumbnailVersion is { } version && thumbnails.OpenRead(file.Id) is { } stream
            ? (stream, version)
            : null;
    }

    /// <summary>Stores a thumbnail rendered by the browser.</summary>
    public async Task<string> SetThumbnailAsync(Guid id, byte[] png, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(png);
        if (!IsAcceptableThumbnail(png))
        {
            throw new AppException(ErrorKind.Invalid, "thumbnailInvalid", "Das Vorschaubild muss ein PNG bis 2 MB und 2048 Pixel sein.");
        }

        var file = await GetAsync(id, cancellationToken);
        await thumbnails.SaveAsync(file.Id, png, cancellationToken);
        file.ThumbnailVersion = NewVersion();
        await repository.SaveAsync(cancellationToken);
        return file.ThumbnailVersion;
    }

    public Task<IReadOnlyList<string>> ListTagsAsync(CancellationToken cancellationToken) =>
        repository.ListTagsAsync(Owner, cancellationToken);

    /// <summary>The groups of the tree view by category and by tag, with the number of files in each.</summary>
    public async Task<FileGroups> ListGroupsAsync(CancellationToken cancellationToken) => new(
        await repository.ListCategoryUsageAsync(Owner, cancellationToken),
        await repository.CountWithoutCategoryAsync(Owner, cancellationToken),
        await repository.ListTagUsageAsync(Owner, cancellationToken),
        await repository.CountWithoutTagsAsync(Owner, cancellationToken));

    public Task<IReadOnlyList<(string Name, int Files)>> ListTagUsageAsync(CancellationToken cancellationToken) =>
        repository.ListTagUsageAsync(Owner, cancellationToken);

    /// <summary>Renames a tag. If the new name exists already, the files move to that tag.</summary>
    public async Task RenameTagAsync(string name, string newName, CancellationToken cancellationToken)
    {
        newName = (newName ?? string.Empty).Trim();
        if (newName.Length is 0 or > MaximumTagLength)
        {
            throw new AppException(ErrorKind.Invalid, "tagNameInvalid", $"Der Tag braucht einen Namen mit höchstens {MaximumTagLength} Zeichen.", new { max = MaximumTagLength });
        }

        var tag = await repository.FindTagAsync(Owner, name, cancellationToken)
            ?? throw new AppException(ErrorKind.NotFound, "tagNotFound", "Tag nicht gefunden.");
        var target = await repository.FindTagAsync(Owner, newName, cancellationToken);
        if (target is null || target.Id == tag.Id)
        {
            tag.Name = newName;
        }
        else
        {
            foreach (var file in await repository.FindFilesWithTagAsync(Owner, tag.Id, cancellationToken))
            {
                file.Tags.RemoveAll(t => t.Id == tag.Id);
                if (file.Tags.All(t => t.Id != target.Id))
                {
                    file.Tags.Add(target);
                }
            }

            repository.Remove(tag);
        }

        await repository.SaveAsync(cancellationToken);
    }

    public async Task DeleteTagAsync(string name, CancellationToken cancellationToken)
    {
        var tag = await repository.FindTagAsync(Owner, name, cancellationToken)
            ?? throw new AppException(ErrorKind.NotFound, "tagNotFound", "Tag nicht gefunden.");
        repository.Remove(tag);
        await repository.SaveAsync(cancellationToken);
    }

    public Task<IReadOnlyList<Category>> ListCategoriesAsync(CancellationToken cancellationToken) =>
        repository.ListCategoriesAsync(Owner, cancellationToken);

    public async Task<Category> CreateCategoryAsync(CategoryRequest request, CancellationToken cancellationToken)
    {
        await categoryValidator.ValidateAndThrowAsync(request, cancellationToken);
        var name = request.Name.Trim();
        var existing = await repository.ListCategoriesAsync(Owner, cancellationToken);
        if (existing.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new AppException(ErrorKind.Conflict, "categoryExists", "Diese Kategorie gibt es schon.");
        }

        var category = new Category { OwnerId = Owner, Name = name };
        repository.Add(category);
        await repository.SaveAsync(cancellationToken);
        return category;
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken cancellationToken)
    {
        var category = (await repository.ListCategoriesAsync(Owner, cancellationToken)).FirstOrDefault(c => c.Id == id)
            ?? throw new AppException(ErrorKind.NotFound, "categoryNotFound", "Kategorie nicht gefunden.");
        repository.Remove(category);
        await repository.SaveAsync(cancellationToken);
    }

    private static void EnsureNotInProject(LibraryFile file)
    {
        if (file.ProjectFileId is not null)
        {
            throw new AppException(ErrorKind.Forbidden, "belongsToProject", "Diese Datei gehört zu einem Projekt und wird dort verwaltet.");
        }
    }

    private static string DisplayPath(Guid ownerId, string rootKey, string path)
    {
        var prefix = $"{ownerId:D}/";
        return rootKey == StorageRoot.LibraryKey && path.StartsWith(prefix, StringComparison.Ordinal)
            ? path[prefix.Length..]
            : path;
    }

    private List<string> Folders(string root, IReadOnlyList<(string RootKey, string RelativePath)> paths)
    {
        // Ordinal: on Linux "Teile" and "teile" are two folders.
        var folders = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (rootKey, path) in paths)
        {
            if (rootKey != root)
            {
                continue;
            }

            var segments = DisplayPath(Owner, rootKey, path).Split('/');
            for (var depth = 1; depth < segments.Length; depth++)
            {
                folders.Add(string.Join('/', segments[..depth]));
            }
        }

        return [.. folders];
    }

    private static string Stem(string path)
    {
        var stem = Path.GetFileNameWithoutExtension(path[(path.LastIndexOf('/') + 1)..]);
        return stem.Length > 200 ? stem[..200] : stem;
    }

    /// <summary>The extension may be left out; changing the format is not possible.</summary>
    private string WithExtension(string? name, string extension)
    {
        var typed = Path.GetExtension(name ?? string.Empty);
        if (string.Equals(typed, extension, StringComparison.OrdinalIgnoreCase))
        {
            return name!;
        }

        if (parsers.Any(p => string.Equals(p.Extension, typed, StringComparison.OrdinalIgnoreCase)))
        {
            throw new AppException(ErrorKind.Invalid, "extensionChange", "Die Dateiendung darf sich nicht ändern.");
        }

        return name + extension;
    }

    private static string NewVersion() => Guid.NewGuid().ToString("N");

    internal static bool IsAcceptableThumbnail(byte[] png)
    {
        // Signature, then the IHDR chunk with width and height at offset 16.
        if (png.Length is < 24 or > MaximumThumbnailBytes || !png.AsSpan(0, 8).SequenceEqual(PngSignature))
        {
            return false;
        }

        var width = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(16));
        var height = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(20));
        return width is > 0 and <= MaximumThumbnailEdge && height is > 0 and <= MaximumThumbnailEdge;
    }
}
