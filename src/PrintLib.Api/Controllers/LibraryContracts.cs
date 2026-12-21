using PrintLib.Application.Library;
using PrintLib.Application.Printing;
using PrintLib.Domain.Library;
using PrintLib.Domain.Printing;

namespace PrintLib.Api.Controllers;

public sealed record FileDto(
    Guid Id,
    string Name,
    string Path,
    string Root,
    ModelFormat Format,
    FileStatus Status,
    long SizeBytes,
    Guid? CategoryId,
    string? CategoryName,
    IReadOnlyList<string> Tags,
    string? ThumbnailVersion,
    DateTime CreatedAtUtc,
    Guid? ProjectId = null,
    ModelStage Stage = ModelStage.None,
    bool IsFavorite = false,
    bool WantToPrint = false,
    int PrintCount = 0,
    int FailedCount = 0,
    DateTime? LastPrintedAtUtc = null,
    int PhotoCount = 0,
    Guid? VersionGroupId = null,
    string VersionLabel = "")
{
    public static FileDto From(LibraryFile f) => new(
        f.Id, f.Name, f.ProjectId is null ? LibraryService.DisplayPath(f) : "Projekt", f.RootKey, f.Format, f.Status, f.SizeBytes,
        f.CategoryId, f.Category?.Name, [.. f.Tags.Select(t => t.Name).Order()], f.ThumbnailVersion, f.CreatedAtUtc, f.ProjectId,
        f.Stage, f.IsFavorite, f.WantToPrint,
        VersionGroupId: f.VersionGroupId, VersionLabel: f.VersionLabel);

    public FileDto With(PrintSummary? summary, int photos) => summary is null
        ? this with { PhotoCount = photos }
        : this with { PrintCount = summary.Printed, FailedCount = summary.Failed, LastPrintedAtUtc = summary.LastPrintedAtUtc, PhotoCount = photos };
}

public sealed record FilePhotoDto(Guid Id, DateTime CreatedAtUtc);

public sealed record LogPrintDto(
    bool Succeeded,
    string? Note,
    DateOnly? Date,
    int Copies = 1,
    decimal WastePercent = 0,
    IReadOnlyList<UsageLineRequest>? Lines = null);

public sealed record UsageLineDto(
    Guid Id,
    int Slot,
    string Material,
    string ColorHex,
    Guid? SpoolId,
    decimal PerCopyMillimetres,
    decimal PerCopyGrams,
    decimal ExtraGrams,
    decimal TotalGrams,
    decimal BookedGrams,
    decimal? Cost,
    bool Deviates);

/// <summary>One entry of the history of prints of a model.</summary>
public sealed record PrintEntryDto(
    Guid Id,
    PrintJobStatus Status,
    DateTime CreatedAtUtc,
    DateTime? FinishedAtUtc,
    string Note,
    PrintJobSource Source,
    Guid? FileId,
    string Name,
    int Copies,
    decimal WastePercent,
    int? PrintTimeSeconds,
    decimal TotalGrams,
    decimal? TotalCost,
    IReadOnlyList<UsageLineDto> Lines)
{
    public static PrintEntryDto From(PrintJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        var lines = job.Usage.OrderBy(u => u.Slot).Select(u => new UsageLineDto(
            u.Id, u.Slot, u.Material, u.ColorHex, u.SpoolId, u.PerCopyMillimetres, u.PerCopyGrams, u.ExtraGrams,
            job.TotalGrams(u), u.BookedGrams, u.Cost, u.Deviates)).ToList();
        return new PrintEntryDto(
            job.Id, job.Status, job.CreatedAtUtc, job.FinishedAtUtc, job.Note, job.Source, job.FileId, job.ProjectName,
            job.Copies, job.WastePercent, job.PrintTimeSeconds, lines.Sum(l => l.TotalGrams),
            lines.Any(l => l.Cost is not null) ? lines.Sum(l => l.Cost ?? 0) : null, lines);
    }
}

public sealed record FileDetailDto(
    FileDto File,
    string Description,
    string Notes,
    IReadOnlyList<ExternalLink> Links,
    PrintSettings PrintSettings,
    long TriangleCount,
    Dimensions? Dimensions,
    IReadOnlyDictionary<string, string> Metadata,
    string Sha256,
    ModelProjectDto? Project = null,
    string Author = "",
    string SourceUrl = "",
    string License = "")
{
    public static FileDetailDto From(LibraryFile f) => new(
        FileDto.From(f), f.Description, f.Notes, f.Links, f.PrintSettings, f.TriangleCount, f.Dimensions, f.Metadata, f.Sha256,
        Author: f.Author, SourceUrl: f.SourceUrl, License: f.License);
}

public sealed record FileListDto(IReadOnlyList<FileDto> Items, int Total);

public sealed record DuplicateDto(Guid Id, string Name, string Path);

public sealed record UploadResultDto(FileDto? File, IReadOnlyList<DuplicateDto> Duplicates);

public sealed record CategoryDto(Guid Id, string Name);

public sealed record AssignedDto(int Files);

public sealed record ArchiveRequest(IReadOnlyList<Guid> Ids);

public sealed record ArchiveDto(string Path, int Files);

public sealed record SlicerLinkDto(string Path);

public sealed record CategoryGroupDto(Guid Id, string Name, int Files);

public sealed record FileGroupsDto(
    IEnumerable<CategoryGroupDto> Categories, int WithoutCategory, IEnumerable<TagDto> Tags, int WithoutTags);

public sealed record TagDto(string Name, int Files);

public sealed record RenameTagRequest(string Name, string NewName);

public sealed record LibraryConfigDto(int MaximumUploadMegabytes, int PreviewWarningMegabytes);

public sealed record ThumbnailDto(string Version);

/// <summary>Where a model lives if it belongs to a project.</summary>
public sealed record ModelProjectDto(Guid ProjectId, string ProjectName, string Folder, string FileName);

public sealed record GcodeUsageDto(IReadOnlyList<UsageLineRequest> Lines, int? PrintSeconds, int? Layers, bool HasFooter);
