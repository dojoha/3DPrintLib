using FluentValidation;
using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Library;
using PrintLib.Application.Storage;
using PrintLib.Domain.Library;
using PrintLib.Domain.Projects;

namespace PrintLib.Application.Projects;

/// <summary>
/// Projects with their own folders and files of any type. The content lies in the library root below a hidden
/// folder, under ids; names and folders only exist in the database.
/// </summary>
public sealed class ProjectService(
    IProjectRepository repository,
    ILibraryRepository library,
    IFileStorage storage,
    IThumbnailStore thumbnails,
    IEnumerable<IModelFileParser> parsers,
    ICurrentUser currentUser,
    TimeProvider time,
    IOptions<LibraryOptions> options,
    IValidator<CreateProjectRequest> createValidator,
    IValidator<UpdateProjectRequest> updateValidator)
{
    public const int MaximumArchiveFiles = 5000;

    /// <summary>Folder of the project files in the model folder; the import skips it.</summary>
    public const string HiddenFolder = ".projects";

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".webp",
    };

    private Guid Owner => currentUser.Id;

    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    private static string StoredFolder(Project project) => $"{HiddenFolder}/{project.Id:D}";

    public static bool IsImage(string name) => ImageExtensions.Contains(Path.GetExtension(name));

    public async Task<IReadOnlyList<ProjectSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var projects = await repository.ListAsync(Owner, cancellationToken);
        var counts = (await repository.CountFilesAsync(Owner, cancellationToken)).ToDictionary(c => c.ProjectId);
        return [.. projects.Select(p =>
            new ProjectSummary(p, counts.GetValueOrDefault(p.Id).Files, counts.GetValueOrDefault(p.Id).Trashed))];
    }

    public async Task<IReadOnlyList<ProjectTree>> TreeAsync(CancellationToken cancellationToken)
    {
        var projects = await repository.ListAsync(Owner, cancellationToken);
        var folders = (await repository.ListAllFoldersAsync(Owner, cancellationToken))
            .ToLookup(f => f.ProjectId, f => f.Path);
        var counts = (await repository.CountFilesAsync(Owner, cancellationToken)).ToDictionary(c => c.ProjectId);
        return [.. projects.Select(p =>
            new ProjectTree(p.Id, p.Name, [.. folders[p.Id].Order(StringComparer.OrdinalIgnoreCase)], counts.GetValueOrDefault(p.Id).Trashed))];
    }

    public async Task<Project> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.FindAsync(Owner, id, cancellationToken)
        ?? throw new AppException(ErrorKind.NotFound, "projectNotFound", "Projekt nicht gefunden.");

    public async Task<Project> CreateAsync(CreateProjectRequest request, CancellationToken cancellationToken)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);
        var name = request.Name.Trim();
        await EnsureNameFreeAsync(name, null, cancellationToken);
        var now = UtcNow;
        var project = new Project { OwnerId = Owner, Name = name, CreatedAtUtc = now, UpdatedAtUtc = now };
        repository.Add(project);
        await repository.SaveAsync(cancellationToken);
        return project;
    }

    public async Task<Project> UpdateAsync(Guid id, UpdateProjectRequest request, CancellationToken cancellationToken)
    {
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);
        var project = await GetAsync(id, cancellationToken);
        var name = request.Name.Trim();
        await EnsureNameFreeAsync(name, project.Id, cancellationToken);

        if (request.CategoryId is { } category
            && (await library.ListCategoriesAsync(Owner, cancellationToken)).All(c => c.Id != category))
        {
            throw new AppException(ErrorKind.Invalid, "categoryUnknown", "Die Kategorie gibt es nicht.");
        }

        if (request.CoverFileId is { } cover
            && (await repository.FindFileAsync(project.Id, cover, cancellationToken)) is not { DeletedAtUtc: null })
        {
            throw new AppException(ErrorKind.Invalid, "coverInvalid", "Das Titelbild muss eine Datei des Projekts sein.");
        }

        var tagNames = (request.Tags ?? [])
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var tags = await library.GetOrCreateTagsAsync(Owner, tagNames, cancellationToken);

        project.Name = name;
        project.Description = request.Description ?? string.Empty;
        project.Notes = request.Notes ?? string.Empty;
        project.CategoryId = request.CategoryId;
        project.Links = [.. request.Links ?? []];
        project.CoverFileId = request.CoverFileId;
        project.Tags.Clear();
        project.Tags.AddRange(tags);
        project.UpdatedAtUtc = UtcNow;
        await repository.SaveAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    /// <summary>Deletes the project with all its files, also the ones in the trash.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        var stored = new List<string>();
        var all = await AllFilesAsync(project.Id, cancellationToken);
        await UnlinkModelsAsync(project.Id, all, cancellationToken);
        foreach (var file in all)
        {
            stored.Add(file.StoredPath);
            repository.Remove(file);
        }

        repository.Remove(project);
        await repository.SaveAsync(cancellationToken);
        foreach (var path in stored)
        {
            storage.Delete(StorageRoot.LibraryKey, path);
        }
    }

    public async Task<FolderListing> ListFolderAsync(Guid id, string? folder, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        var path = LibraryPath.Folder(folder);
        var folders = await repository.ListFoldersAsync(project.Id, cancellationToken);
        if (path.Length > 0 && !folders.Any(f => Same(f.Path, path)))
        {
            throw new AppException(ErrorKind.NotFound, "folderNotFound", "Ordner nicht gefunden.");
        }

        var files = await repository.ListFilesAsync(project.Id, trashed: false, cancellationToken);
        var models = (await repository.ListModelsAsync(project.Id, cancellationToken)).ToDictionary(m => m.ProjectFileId);

        var children = folders
            .Where(f => Same(Parent(f.Path), path))
            .OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
            .Select(f => new FolderEntry(
                Last(f.Path),
                f.Path,
                files.Count(x => Same(x.Folder, f.Path) || IsInside(x.Folder, f.Path)),
                folders.Count(x => Same(Parent(x.Path), f.Path))));
        return new FolderListing(path, [.. children], [.. Describe(files.Where(f => Same(f.Folder, path)), models)]);
    }

    public async Task<IReadOnlyList<ProjectFileInfo>> ListTrashAsync(Guid id, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        var files = await repository.ListFilesAsync(project.Id, trashed: true, cancellationToken);
        return [.. Describe(files, [])];
    }

    public async Task CreateFolderAsync(Guid id, FolderRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var project = await GetAsync(id, cancellationToken);
        var path = LibraryPath.Folder(request.Path);
        if (path.Length == 0)
        {
            throw new AppException(ErrorKind.Invalid, "folderNameRequired", "Bitte einen Ordnernamen angeben.");
        }

        var folders = await repository.ListFoldersAsync(project.Id, cancellationToken);
        if (folders.Any(f => Same(f.Path, path)))
        {
            throw new AppException(ErrorKind.Conflict, "folderExists", "Diesen Ordner gibt es schon.");
        }

        EnsureFolders(project.Id, folders, path);
        await repository.SaveAsync(cancellationToken);
    }

    /// <summary>Renames or moves a folder with everything in it.</summary>
    public async Task MoveFolderAsync(Guid id, MoveFolderRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var project = await GetAsync(id, cancellationToken);
        var path = LibraryPath.Folder(request.Path);
        var target = LibraryPath.Folder(request.NewPath);
        var folders = (await repository.ListFoldersAsync(project.Id, cancellationToken)).ToList();
        if (path.Length == 0 || target.Length == 0)
        {
            throw new AppException(ErrorKind.Invalid, "folderNameRequired", "Bitte einen Ordnernamen angeben.");
        }

        if (!folders.Any(f => Same(f.Path, path)))
        {
            throw new AppException(ErrorKind.NotFound, "folderNotFound", "Ordner nicht gefunden.");
        }

        if (Same(path, target) || IsInside(target, path))
        {
            throw new AppException(ErrorKind.Invalid, "folderIntoItself", "Ein Ordner kann nicht in sich selbst liegen.");
        }

        if (folders.Any(f => Same(f.Path, target)))
        {
            throw new AppException(ErrorKind.Conflict, "folderExists", "Diesen Ordner gibt es schon.");
        }

        var inside = folders.Where(f => Same(f.Path, path) || IsInside(f.Path, path)).ToList();
        var files = (await AllFilesAsync(project.Id, cancellationToken))
            .Where(f => Same(f.Folder, path) || IsInside(f.Folder, path)).ToList();
        EnsureFolders(project.Id, folders, Parent(target));
        foreach (var folder in inside)
        {
            folder.Path = LibraryPath.Combine(target, folder.Path[path.Length..].TrimStart('/'));
        }

        foreach (var file in files)
        {
            file.Folder = file.Folder.Length == path.Length ? target : LibraryPath.Combine(target, file.Folder[(path.Length + 1)..]);
            file.UpdatedAtUtc = UtcNow;
        }

        await repository.SaveAsync(cancellationToken);
    }

    /// <summary>Removes a folder; its files go to the trash. Returns the number of files moved there.</summary>
    public async Task<int> DeleteFolderAsync(Guid id, string path, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        var folder = LibraryPath.Folder(path);
        var folders = await repository.ListFoldersAsync(project.Id, cancellationToken);
        if (folder.Length == 0 || !folders.Any(f => Same(f.Path, folder)))
        {
            throw new AppException(ErrorKind.NotFound, "folderNotFound", "Ordner nicht gefunden.");
        }

        var files = (await repository.ListFilesAsync(project.Id, trashed: false, cancellationToken))
            .Where(f => Same(f.Folder, folder) || IsInside(f.Folder, folder)).ToList();
        await TrashCoreAsync(project, files, cancellationToken);
        foreach (var gone in folders.Where(f => Same(f.Path, folder) || IsInside(f.Path, folder)))
        {
            repository.Remove(gone);
        }

        await repository.SaveAsync(cancellationToken);
        return files.Count;
    }

    public async Task<UploadedProjectFile> UploadAsync(
        Guid id, Stream content, string fileName, string? folder, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        // Browsers may send the relative path of a folder upload as the file name.
        var name = LibraryPath.FileName(fileName.Split('/', '\\')[^1]);
        var target = LibraryPath.Folder(folder);
        var extension = StoredExtension(name);

        await using var staged = await storage.StageAsync(
            StorageRoot.LibraryKey, StoredFolder(project), content, options.Value.MaximumUploadBytes, cancellationToken);

        // G-code stays a plain project file; only models get a library entry there.
        var parser = parsers.FirstOrDefault(p => p.Extension == extension && p.Format is not (ModelFormat.Gcode or ModelFormat.Scad));
        ModelInfo? info = null;
        Localized? warning = null;
        if (parser is not null)
        {
            await using var stream = staged.OpenRead();
            try
            {
                info = await parser.ParseAsync(stream, cancellationToken);
            }
            catch (InvalidModelException exception)
            {
                warning = new Localized("modelStoredWithoutPreview", ErrorArgs.From(new { name, reason = exception.Reason }));
            }
        }

        var folders = await repository.ListFoldersAsync(project.Id, cancellationToken);
        var taken = (await repository.ListFilesAsync(project.Id, trashed: false, cancellationToken))
            .Where(f => Same(f.Folder, target)).Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var finalName = FreeName(name, taken);

        var now = UtcNow;
        var fileId = Guid.CreateVersion7();
        var stored = staged.Commit(StoredFolder(project), $"{fileId:N}{extension}");
        var file = new ProjectFile
        {
            Id = fileId,
            ProjectId = project.Id,
            OwnerId = Owner,
            Folder = target,
            Name = finalName,
            SizeBytes = staged.Length,
            Sha256 = staged.Sha256,
            StoredPath = stored,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        LibraryFile? model = null;
        try
        {
            EnsureFolders(project.Id, folders, target);
            repository.Add(file);
            if (parser is not null && info is not null)
            {
                model = await LinkModelAsync(project, file, parser.Format, info, cancellationToken);
            }

            project.UpdatedAtUtc = now;
            await repository.SaveAsync(cancellationToken);
        }
        catch
        {
            // Without a database entry the file would be unreachable.
            storage.Delete(StorageRoot.LibraryKey, stored);
            if (model is not null)
            {
                thumbnails.Delete(model.Id);
            }

            throw;
        }

        return new UploadedProjectFile(new ProjectFileInfo(file, model?.Id, model?.ThumbnailVersion), model, warning);
    }

    /// <summary>
    /// Takes models of the library into the project. Files of the own library are moved there, so that the entry
    /// with its category, tags and preview becomes the model of the project. Files of an import root stay where
    /// they are and are copied.
    /// </summary>
    public async Task<AddedFromLibrary> AddLibraryFilesAsync(
        Guid id, AddLibraryFilesRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Ids is not { Count: > 0 and <= MaximumArchiveFiles })
        {
            throw new AppException(ErrorKind.Invalid, "selectionSize", $"Bitte 1 bis {MaximumArchiveFiles} Dateien wählen.", new { max = MaximumArchiveFiles });
        }

        var project = await GetAsync(id, cancellationToken);
        var target = LibraryPath.Folder(request.Folder);
        var folders = await repository.ListFoldersAsync(project.Id, cancellationToken);
        var taken = (await repository.ListFilesAsync(project.Id, trashed: false, cancellationToken))
            .Where(f => Same(f.Folder, target)).Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var storedFolder = StoredFolder(project);
        var now = UtcNow;

        var moved = new List<(LibraryFile Entry, string OldPath, string NewPath)>();
        var copied = new List<(string Path, Guid ModelId)>();
        var skipped = 0;
        try
        {
            foreach (var entryId in request.Ids.Distinct())
            {
                var entry = await library.FindAsync(Owner, entryId, cancellationToken);
                if (entry is null || entry.ProjectId is not null || entry.Status == FileStatus.Missing)
                {
                    skipped++;
                    continue;
                }

                var fileName = Path.GetFileName(entry.RelativePath);
                var extension = StoredExtension(fileName);
                var name = FreeName(LibraryPath.FileName(fileName), taken);
                var fileId = Guid.CreateVersion7();
                var storedName = $"{fileId:N}{extension}";
                string stored;
                try
                {
                    if (entry.RootKey == StorageRoot.LibraryKey)
                    {
                        stored = storage.Move(entry.RootKey, entry.RelativePath, storedFolder, storedName);
                        moved.Add((entry, entry.RelativePath, stored));
                    }
                    else
                    {
                        await using var source = storage.OpenRead(entry.RootKey, entry.RelativePath)
                            ?? throw new AppException(ErrorKind.NotFound, "fileGone", "Die Datei ist nicht mehr vorhanden.");
                        await using var staged = await storage.StageAsync(
                            StorageRoot.LibraryKey, storedFolder, source, long.MaxValue, cancellationToken);
                        stored = staged.Commit(storedFolder, storedName);
                        copied.Add((stored, Guid.Empty));
                    }
                }
                catch (AppException exception) when (exception.Kind == ErrorKind.NotFound)
                {
                    skipped++;
                    continue;
                }

                taken.Add(name);
                var file = new ProjectFile
                {
                    Id = fileId,
                    ProjectId = project.Id,
                    OwnerId = Owner,
                    Folder = target,
                    Name = name,
                    SizeBytes = entry.SizeBytes,
                    Sha256 = entry.Sha256,
                    StoredPath = stored,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now,
                };
                repository.Add(file);
                if (entry.RootKey == StorageRoot.LibraryKey)
                {
                    entry.RelativePath = stored;
                    entry.ProjectId = project.Id;
                    entry.ProjectFileId = file.Id;
                    entry.UpdatedAtUtc = now;
                }
                else
                {
                    var model = await CopyEntryAsync(entry, project, file, stored, now, cancellationToken);
                    copied[^1] = (stored, model.Id);
                }
            }

            EnsureFolders(project.Id, folders, target);
            project.UpdatedAtUtc = now;
            await repository.SaveAsync(cancellationToken);
        }
        catch
        {
            // Without a database entry the files would be unreachable: put everything back.
            foreach (var (entry, oldPath, newPath) in moved)
            {
                var split = oldPath.LastIndexOf('/');
                storage.Move(entry.RootKey, newPath, split < 0 ? string.Empty : oldPath[..split], oldPath[(split + 1)..]);
            }

            foreach (var (path, modelId) in copied)
            {
                storage.Delete(StorageRoot.LibraryKey, path);
                if (modelId != Guid.Empty)
                {
                    thumbnails.Delete(modelId);
                }
            }

            throw;
        }

        return new AddedFromLibrary(moved.Count + copied.Count, skipped);
    }

    /// <summary>A model entry for the copy of an imported file, with everything the user entered.</summary>
    private async Task<LibraryFile> CopyEntryAsync(
        LibraryFile source, Project project, ProjectFile file, string stored, DateTime now, CancellationToken cancellationToken)
    {
        var model = new LibraryFile
        {
            OwnerId = Owner,
            RootKey = StorageRoot.LibraryKey,
            RelativePath = stored,
            Format = source.Format,
            SizeBytes = source.SizeBytes,
            Sha256 = source.Sha256,
            Name = source.Name,
            Description = source.Description,
            Notes = source.Notes,
            CategoryId = source.CategoryId,
            Links = [.. source.Links],
            PrintSettings = source.PrintSettings,
            TriangleCount = source.TriangleCount,
            Dimensions = source.Dimensions,
            Metadata = new Dictionary<string, string>(source.Metadata),
            ProjectId = project.Id,
            ProjectFileId = file.Id,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        model.Tags.AddRange(source.Tags);
        if (thumbnails.OpenRead(source.Id) is { } png)
        {
            await using (png)
            {
                using var buffer = new MemoryStream();
                await png.CopyToAsync(buffer, cancellationToken);
                await thumbnails.SaveAsync(model.Id, buffer.ToArray(), cancellationToken);
            }

            model.ThumbnailVersion = Guid.NewGuid().ToString("N");
        }

        library.Add(model);
        return model;
    }

    public async Task<ProjectFile> MoveFileAsync(
        Guid id, Guid fileId, MoveProjectFileRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var project = await GetAsync(id, cancellationToken);
        var file = await FindActiveFileAsync(project.Id, fileId, cancellationToken);
        var folder = request.Folder is null ? file.Folder : LibraryPath.Folder(request.Folder);
        var name = file.Name;
        if (request.Name is not null)
        {
            name = LibraryPath.FileName(request.Name);
            if (!string.Equals(Path.GetExtension(name), Path.GetExtension(file.Name), StringComparison.OrdinalIgnoreCase))
            {
                name = LibraryPath.FileName(name + Path.GetExtension(file.Name));
            }
        }

        var others = await repository.ListFilesAsync(project.Id, trashed: false, cancellationToken);
        if (others.Any(f => f.Id != file.Id && Same(f.Folder, folder) && string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new AppException(ErrorKind.Conflict, "fileNameTaken", "In diesem Ordner gibt es schon eine Datei mit diesem Namen.");
        }

        EnsureFolders(project.Id, await repository.ListFoldersAsync(project.Id, cancellationToken), folder);
        if (name != file.Name)
        {
            // The library shows the name without extension; keep it in step unless it was changed by hand.
            var link = (await repository.ListModelsAsync(project.Id, cancellationToken)).FirstOrDefault(m => m.ProjectFileId == file.Id);
            if (link is not null && await library.FindAsync(Owner, link.LibraryFileId, cancellationToken) is { } entry
                && entry.Name == Path.GetFileNameWithoutExtension(file.Name))
            {
                entry.Name = Path.GetFileNameWithoutExtension(name);
            }
        }

        file.Folder = folder;
        file.Name = name;
        file.UpdatedAtUtc = UtcNow;
        await repository.SaveAsync(cancellationToken);
        return file;
    }

    public async Task TrashFileAsync(Guid id, Guid fileId, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        await TrashCoreAsync(project, [await FindActiveFileAsync(project.Id, fileId, cancellationToken)], cancellationToken);
        await repository.SaveAsync(cancellationToken);
    }

    public async Task RestoreFileAsync(Guid id, Guid fileId, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        var file = await repository.FindFileAsync(project.Id, fileId, cancellationToken);
        if (file is not { DeletedAtUtc: not null })
        {
            throw new AppException(ErrorKind.NotFound, "notInTrash", "Die Datei liegt nicht im Papierkorb.");
        }

        var folders = await repository.ListFoldersAsync(project.Id, cancellationToken);
        EnsureFolders(project.Id, folders, file.Folder);
        var taken = (await repository.ListFilesAsync(project.Id, trashed: false, cancellationToken))
            .Where(f => Same(f.Folder, file.Folder)).Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        file.Name = FreeName(file.Name, taken);
        file.DeletedAtUtc = null;
        file.UpdatedAtUtc = UtcNow;

        // The library entry was removed with the trash; read the model again.
        var parser = parsers.FirstOrDefault(p => p.Extension == StoredExtension(file.Name) && p.Format is not (ModelFormat.Gcode or ModelFormat.Scad));
        if (parser is not null && storage.OpenRead(StorageRoot.LibraryKey, file.StoredPath) is { } stream)
        {
            await using (stream)
            {
                try
                {
                    var info = await parser.ParseAsync(stream, cancellationToken);
                    await LinkModelAsync(project, file, parser.Format, info, cancellationToken);
                }
                catch (InvalidModelException)
                {
                    // Stays a plain file without preview.
                }
            }
        }

        await repository.SaveAsync(cancellationToken);
    }

    public async Task PurgeFileAsync(Guid id, Guid fileId, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        var file = await repository.FindFileAsync(project.Id, fileId, cancellationToken);
        if (file is not { DeletedAtUtc: not null })
        {
            throw new AppException(ErrorKind.NotFound, "notInTrash", "Die Datei liegt nicht im Papierkorb.");
        }

        repository.Remove(file);
        await repository.SaveAsync(cancellationToken);
        storage.Delete(StorageRoot.LibraryKey, file.StoredPath);
    }

    /// <summary>Deletes everything in the trash for good. Returns the number of files.</summary>
    public async Task<int> EmptyTrashAsync(Guid id, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        var files = await repository.ListFilesAsync(project.Id, trashed: true, cancellationToken);
        foreach (var file in files)
        {
            repository.Remove(file);
        }

        await repository.SaveAsync(cancellationToken);
        foreach (var file in files)
        {
            storage.Delete(StorageRoot.LibraryKey, file.StoredPath);
        }

        return files.Count;
    }

    public async Task<(Stream Content, string FileName)> OpenContentAsync(
        Guid id, Guid fileId, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        var file = await FindActiveFileAsync(project.Id, fileId, cancellationToken);
        var stream = storage.OpenRead(StorageRoot.LibraryKey, file.StoredPath)
            ?? throw new AppException(ErrorKind.NotFound, "fileGone", "Die Datei ist nicht mehr vorhanden.");
        return (stream, file.Name);
    }

    /// <summary>The files for a ZIP: the chosen ones, or a folder, or the whole project. Names keep the folders.</summary>
    public async Task<IReadOnlyList<ArchiveEntry>> PrepareArchiveAsync(
        Guid id, ProjectArchiveRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var project = await GetAsync(id, cancellationToken);
        var folder = LibraryPath.Folder(request.Folder);
        var files = await repository.ListFilesAsync(project.Id, trashed: false, cancellationToken);
        IEnumerable<ProjectFile> chosen = request.Ids is { Count: > 0 } ids
            ? files.Where(f => ids.Contains(f.Id))
            : files.Where(f => folder.Length == 0 || Same(f.Folder, folder) || IsInside(f.Folder, folder));
        var list = chosen.OrderBy(f => f.Folder, StringComparer.OrdinalIgnoreCase)
            .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count == 0 || list.Count > MaximumArchiveFiles)
        {
            throw new AppException(ErrorKind.Invalid, "selectionSize", $"Bitte 1 bis {MaximumArchiveFiles} Dateien wählen.", new { max = MaximumArchiveFiles });
        }

        // Inside a folder the names start at that folder, so that the ZIP has no empty top levels.
        var basePath = request.Ids is { Count: > 0 } ? string.Empty : folder;
        var names = Archive.UniqueNames(list.Select(f =>
        {
            var inside = basePath.Length == 0 ? f.Folder : Same(f.Folder, basePath) ? string.Empty : f.Folder[(basePath.Length + 1)..];
            return inside.Length == 0 ? f.Name : $"{inside}/{f.Name}";
        }));
        return [.. list.Select((f, i) => new ArchiveEntry(StorageRoot.LibraryKey, f.StoredPath, names[i]))];
    }

    /// <summary>The image of the project: a preview of the model or the image file itself.</summary>
    public async Task<(Stream Content, string ContentType, string Version)?> OpenCoverAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var project = await GetAsync(id, cancellationToken);
        if (project.CoverFileId is not { } coverId
            || await repository.FindFileAsync(project.Id, coverId, cancellationToken) is not { DeletedAtUtc: null } file)
        {
            return null;
        }

        var version = file.UpdatedAtUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var link = (await repository.ListModelsAsync(project.Id, cancellationToken)).FirstOrDefault(m => m.ProjectFileId == file.Id);
        if (link is not null)
        {
            return thumbnails.OpenRead(link.LibraryFileId) is { } png ? (png, "image/png", link.ThumbnailVersion ?? version) : null;
        }

        return IsImage(file.Name) && storage.OpenRead(StorageRoot.LibraryKey, file.StoredPath) is { } image
            ? (image, ImageType(file.Name), version)
            : null;
    }

    /// <summary>Where a library entry lives, if it is the model of a project.</summary>
    public async Task<(Guid ProjectId, string ProjectName, string Folder, string FileName)?> DescribeModelAsync(
        LibraryFile model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.ProjectId is not { } projectId || model.ProjectFileId is not { } fileId
            || await repository.FindAsync(Owner, projectId, cancellationToken) is not { } project
            || await repository.FindFileAsync(projectId, fileId, cancellationToken) is not { } file)
        {
            return null;
        }

        return (project.Id, project.Name, file.Folder, file.Name);
    }

    private static string ImageType(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        _ => "image/jpeg",
    };

    /// <summary>The extension as stored: lower case and plain, whatever the client sent.</summary>
    private static string StoredExtension(string name)
    {
        var extension = Path.GetExtension(name).ToLowerInvariant();
        return extension.Length is > 1 and <= 10 && extension.Skip(1).All(char.IsAsciiLetterOrDigit) ? extension : string.Empty;
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the path lies below the folder.</summary>
    private static bool IsInside(string path, string folder) =>
        folder.Length > 0 && path.Length > folder.Length
        && path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);

    private static string Parent(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash < 0 ? string.Empty : path[..slash];
    }

    private static string Last(string path) => path[(path.LastIndexOf('/') + 1)..];

    private static string FreeName(string name, HashSet<string> taken)
    {
        var candidate = name;
        for (var number = 2; taken.Contains(candidate); number++)
        {
            candidate = LibraryPath.Numbered(name, number);
        }

        return candidate;
    }

    /// <summary>Creates the folder and its parents, as far as they do not exist.</summary>
    private void EnsureFolders(Guid projectId, IReadOnlyList<ProjectFolder> existing, string path)
    {
        var known = existing.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var current = string.Empty;
        foreach (var segment in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            current = current.Length == 0 ? segment : $"{current}/{segment}";
            if (known.Add(current))
            {
                repository.Add(new ProjectFolder { ProjectId = projectId, Path = current });
            }
        }
    }

    private async Task EnsureNameFreeAsync(string name, Guid? except, CancellationToken cancellationToken)
    {
        if ((await repository.ListAsync(Owner, cancellationToken))
            .Any(p => p.Id != except && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new AppException(ErrorKind.Conflict, "projectNameTaken", "Ein Projekt mit diesem Namen gibt es schon.");
        }
    }

    private async Task<IReadOnlyList<ProjectFile>> AllFilesAsync(Guid projectId, CancellationToken cancellationToken) =>
        [.. await repository.ListFilesAsync(projectId, trashed: false, cancellationToken),
         .. await repository.ListFilesAsync(projectId, trashed: true, cancellationToken)];

    private async Task<ProjectFile> FindActiveFileAsync(Guid projectId, Guid fileId, CancellationToken cancellationToken) =>
        await repository.FindFileAsync(projectId, fileId, cancellationToken) is { DeletedAtUtc: null } file
            ? file
            : throw new AppException(ErrorKind.NotFound, "fileNotFound", "Datei nicht gefunden.");

    private static IEnumerable<ProjectFileInfo> Describe(IEnumerable<ProjectFile> files, Dictionary<Guid, ModelLink> models) =>
        files.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).Select(f =>
            models.TryGetValue(f.Id, out var link)
                ? new ProjectFileInfo(f, link.LibraryFileId, link.ThumbnailVersion)
                : new ProjectFileInfo(f, null, null));

    private async Task TrashCoreAsync(Project project, IReadOnlyList<ProjectFile> files, CancellationToken cancellationToken)
    {
        await UnlinkModelsAsync(project.Id, files, cancellationToken);
        var now = UtcNow;
        foreach (var file in files)
        {
            file.DeletedAtUtc = now;
            file.UpdatedAtUtc = now;
            if (project.CoverFileId == file.Id)
            {
                project.CoverFileId = null;
            }
        }
    }

    /// <summary>Removes the library entries of the models, so that they disappear from the library.</summary>
    private async Task UnlinkModelsAsync(Guid projectId, IEnumerable<ProjectFile> files, CancellationToken cancellationToken)
    {
        var wanted = files.Select(f => f.Id).ToHashSet();
        foreach (var link in (await repository.ListModelsAsync(projectId, cancellationToken)).Where(m => wanted.Contains(m.ProjectFileId)))
        {
            if (await library.FindAsync(Owner, link.LibraryFileId, cancellationToken) is { } entry)
            {
                library.Remove(entry);
                thumbnails.Delete(entry.Id);
            }
        }
    }

    private async Task<LibraryFile> LinkModelAsync(
        Project project, ProjectFile file, ModelFormat format, ModelInfo info, CancellationToken cancellationToken)
    {
        var now = UtcNow;
        var displayName = Path.GetFileNameWithoutExtension(file.Name);
        var model = new LibraryFile
        {
            OwnerId = Owner,
            RootKey = StorageRoot.LibraryKey,
            RelativePath = file.StoredPath,
            Format = format,
            SizeBytes = file.SizeBytes,
            Sha256 = file.Sha256,
            Name = displayName.Length > 200 ? displayName[..200] : displayName,
            TriangleCount = info.TriangleCount,
            PrintSeconds = info.PrintSeconds,
            Dimensions = info.Dimensions,
            Metadata = info.Metadata,
            PrintSettings = info.PrintSettings,
            ProjectId = project.Id,
            ProjectFileId = file.Id,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        if (info.ThumbnailPng is { } png && LibraryService.IsAcceptableThumbnail(png))
        {
            await thumbnails.SaveAsync(model.Id, png, cancellationToken);
            model.ThumbnailVersion = Guid.NewGuid().ToString("N");
        }

        library.Add(model);
        return model;
    }
}
