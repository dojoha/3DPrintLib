using PrintLib.Application.Common;
using PrintLib.Application.Projects;
using PrintLib.Domain.Library;
using PrintLib.Domain.Projects;

namespace PrintLib.Api.Controllers;

public sealed record ProjectDto(
    Guid Id,
    string Name,
    string Description,
    string Notes,
    Guid? CategoryId,
    string? CategoryName,
    IReadOnlyList<string> Tags,
    IReadOnlyList<ExternalLink> Links,
    Guid? CoverFileId,
    int Files,
    int Trashed,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static ProjectDto From(Project p, int files = 0, int trashed = 0) => new(
        p.Id, p.Name, p.Description, p.Notes, p.CategoryId, p.Category?.Name, [.. p.Tags.Select(t => t.Name).Order()],
        p.Links, p.CoverFileId, files, trashed, p.CreatedAtUtc, p.UpdatedAtUtc);
}

public sealed record ProjectFileDto(
    Guid Id,
    string Name,
    string Folder,
    long SizeBytes,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    DateTime? DeletedAtUtc,
    bool IsImage,
    Guid? ModelId,
    string? ThumbnailVersion)
{
    public static ProjectFileDto From(ProjectFileInfo i) => new(
        i.File.Id, i.File.Name, i.File.Folder, i.File.SizeBytes, i.File.CreatedAtUtc, i.File.UpdatedAtUtc,
        i.File.DeletedAtUtc, ProjectService.IsImage(i.File.Name), i.LibraryFileId, i.ThumbnailVersion);
}

public sealed record FolderListingDto(
    string Folder, IReadOnlyList<FolderEntry> Folders, IReadOnlyList<ProjectFileDto> Files);

public sealed record UploadedProjectFileDto(ProjectFileDto File, FileDto? Model, Localized? Warning);

public sealed record RemovedDto(int Files);
