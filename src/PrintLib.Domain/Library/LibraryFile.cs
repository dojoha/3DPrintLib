namespace PrintLib.Domain.Library;

public enum ModelFormat
{
    Stl,
    ThreeMf,
    Gcode,
}

/// <summary>How far the user got with a model; independent of whether the file is there.</summary>
public enum ModelStage
{
    None,
    Idea,
    Tested,
    Proven,
    Rejected,
}

public enum FileStatus
{
    Available,
    Missing,
    Changed,
}

public sealed record ExternalLink(string Title, string Url);

public sealed record PrintSettings
{
    public double? LayerHeightMm { get; init; }

    public int? InfillPercent { get; init; }

    public bool? Supports { get; init; }

    public double? NozzleDiameterMm { get; init; }

    public int? WallLoops { get; init; }

    public string? Material { get; init; }

    public string? Printer { get; init; }
}

/// <summary>Size of the bounding box in millimetres.</summary>
public sealed record Dimensions(double X, double Y, double Z);

public sealed class Category
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    public required string Name { get; set; }
}

public sealed class Tag
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    public required string Name { get; set; }
}

/// <summary>A reference to a model file (ADR 0003). The file itself stays in the file system.</summary>
public sealed class LibraryFile
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    public required string RootKey { get; init; }

    /// <summary>Relative to the root, separated by '/'.</summary>
    public required string RelativePath { get; set; }

    public required ModelFormat Format { get; init; }

    public required long SizeBytes { get; set; }

    public required string Sha256 { get; set; }

    public FileStatus Status { get; set; } = FileStatus.Available;

    public ModelStage Stage { get; set; } = ModelStage.None;

    public bool IsFavorite { get; set; }

    /// <summary>On the list of things to print.</summary>
    public bool WantToPrint { get; set; }

    public required string Name { get; set; }

    public string Description { get; set; } = string.Empty;

    public string Notes { get; set; } = string.Empty;

    public Guid? CategoryId { get; set; }

    public Category? Category { get; set; }

    public List<Tag> Tags { get; } = [];

    public List<ExternalLink> Links { get; set; } = [];

    public PrintSettings PrintSettings { get; set; } = new();

    public long TriangleCount { get; set; }

    public Dimensions? Dimensions { get; set; }

    /// <summary>Further values read from the file, for display only.</summary>
    public Dictionary<string, string> Metadata { get; set; } = [];

    /// <summary>Changes with every new thumbnail; null as long as there is none.</summary>
    public string? ThumbnailVersion { get; set; }

    /// <summary>The content could not be drawn, so the background worker does not try again.</summary>
    public bool ThumbnailFailed { get; set; }

    /// <summary>Set for the models of a project; they are managed there and not in a library folder.</summary>
    public Guid? ProjectId { get; set; }

    public Guid? ProjectFileId { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public required DateTime UpdatedAtUtc { get; set; }
}

/// <summary>A picture of a finished print. Kept in the database, so that a database backup contains the photos.</summary>
public sealed class FilePhoto
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid FileId { get; init; }

    public required byte[] Jpeg { get; init; }

    public required DateTime CreatedAtUtc { get; init; }
}
