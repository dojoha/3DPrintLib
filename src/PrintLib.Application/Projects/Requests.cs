using FluentValidation;
using PrintLib.Application.Common;
using PrintLib.Domain.Library;
using PrintLib.Domain.Projects;

namespace PrintLib.Application.Projects;

public sealed record CreateProjectRequest(string Name);

public sealed record UpdateProjectRequest(
    string Name,
    string? Description,
    string? Notes,
    Guid? CategoryId,
    IReadOnlyList<string>? Tags,
    IReadOnlyList<ExternalLink>? Links,
    Guid? CoverFileId);

public sealed record FolderRequest(string Path);

public sealed record MoveFolderRequest(string Path, string NewPath);

/// <summary>Null keeps the value. The folder is the target folder, an empty string is the top.</summary>
public sealed record MoveProjectFileRequest(string? Folder, string? Name);

public sealed record ProjectArchiveRequest(string? Folder, IReadOnlyList<Guid>? Ids);

/// <summary>Library entries to take into a project, into the folder of the project (empty: the top).</summary>
public sealed record AddLibraryFilesRequest(IReadOnlyList<Guid> Ids, string? Folder);

/// <summary>Skipped are entries that are unknown, already belong to a project or whose file is gone.</summary>
public sealed record AddedFromLibrary(int Added, int Skipped);

public sealed class CreateProjectValidator : AbstractValidator<CreateProjectRequest>
{
    public CreateProjectValidator() => RuleFor(r => r.Name).NotEmpty().MaximumLength(200);
}

public sealed class UpdateProjectValidator : AbstractValidator<UpdateProjectRequest>
{
    public UpdateProjectValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(200);
        RuleFor(r => r.Description).MaximumLength(10_000);
        RuleFor(r => r.Notes).MaximumLength(10_000);
        RuleFor(r => r.Tags).Must(t => t is null || t.Count <= 30).WithMessage("Höchstens 30 Tags.").WithErrorCode("maxTags").WithState(_ => new { max = 30 });
        RuleForEach(r => r.Tags).NotEmpty().MaximumLength(50);
        RuleFor(r => r.Links).Must(l => l is null || l.Count <= 20).WithMessage("Höchstens 20 Links.").WithErrorCode("maxLinks").WithState(_ => new { max = 20 });
        RuleForEach(r => r.Links).ChildRules(link =>
        {
            link.RuleFor(l => l.Title).NotNull().MaximumLength(200);

            // Only web addresses: a "javascript:" link would run in the application.
            link.RuleFor(l => l.Url).NotEmpty().MaximumLength(2000)
                .Must(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
                .WithMessage("Links müssen mit http:// oder https:// beginnen.").WithErrorCode("linkScheme");
        });
    }
}

public sealed record ProjectSummary(Project Project, int Files, int Trashed);

/// <summary>A project file with what the library knows about it, if it is a model.</summary>
public sealed record ProjectFileInfo(ProjectFile File, Guid? LibraryFileId, string? ThumbnailVersion);

public sealed record FolderEntry(string Name, string Path, int Files, int Folders);

public sealed record FolderListing(
    string Folder, IReadOnlyList<FolderEntry> Folders, IReadOnlyList<ProjectFileInfo> Files);

public sealed record ProjectTree(Guid Id, string Name, IReadOnlyList<string> Folders, int Trashed);

public sealed record UploadedProjectFile(ProjectFileInfo File, LibraryFile? Model, Localized? Warning);
