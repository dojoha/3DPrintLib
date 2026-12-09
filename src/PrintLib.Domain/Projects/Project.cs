using PrintLib.Domain.Library;

namespace PrintLib.Domain.Projects;

/// <summary>Several files that belong together, in a folder structure of its own.</summary>
public sealed class Project
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    public required string Name { get; set; }

    public string Description { get; set; } = string.Empty;

    public string Notes { get; set; } = string.Empty;

    public Guid? CategoryId { get; set; }

    public Category? Category { get; set; }

    public List<Tag> Tags { get; } = [];

    public List<ExternalLink> Links { get; set; } = [];

    /// <summary>A file of this project whose image stands for the project.</summary>
    public Guid? CoverFileId { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public required DateTime UpdatedAtUtc { get; set; }
}

/// <summary>A folder, also an empty one. The path is relative to the project, separated by '/'.</summary>
public sealed class ProjectFolder
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid ProjectId { get; init; }

    public required string Path { get; set; }
}

/// <summary>
/// A file of any type. It is stored under an id of its own, so that renaming and moving only changes the
/// database. Models (STL, 3MF) additionally have an entry in the library, which points back by ProjectFileId.
/// </summary>
public sealed class ProjectFile
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid ProjectId { get; init; }

    public required Guid OwnerId { get; init; }

    /// <summary>The folder inside the project; empty for the top.</summary>
    public required string Folder { get; set; }

    public required string Name { get; set; }

    public required long SizeBytes { get; init; }

    public required string Sha256 { get; init; }

    /// <summary>Where the content lies, relative to the library root.</summary>
    public required string StoredPath { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    public required DateTime UpdatedAtUtc { get; set; }

    /// <summary>Set while the file is in the trash.</summary>
    public DateTime? DeletedAtUtc { get; set; }
}
