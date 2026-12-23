namespace PrintLib.Domain.Library;

public enum ModelFormat
{
    Stl,
    ThreeMf,
    Gcode,

    /// <summary>OpenSCAD source code.</summary>
    Scad,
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

    /// <summary>Where the model comes from and under which licence it may be passed on.</summary>
    public string Author { get; set; } = string.Empty;

    public string SourceUrl { get; set; } = string.Empty;

    public string License { get; set; } = string.Empty;

    /// <summary>Files with the same group id are versions of the same part ("Halter v1, v2").</summary>
    public Guid? VersionGroupId { get; set; }

    public string VersionLabel { get; set; } = string.Empty;

    private PrintSettings _printSettings = new();
    private Dimensions? _dimensions;

    public PrintSettings PrintSettings
    {
        get => _printSettings;
        set
        {
            _printSettings = value;
            Material = value?.Material is { Length: > 0 } material ? (material.Length > MaterialLength ? material[..MaterialLength] : material) : null;
        }
    }

    public const int MaterialLength = 100;

    /// <summary>A copy of the material of the print settings, so that the list can be filtered by it.</summary>
    public string? Material { get; private set; }

    /// <summary>The estimated print time, if the file knows it (G-code, sliced 3MF).</summary>
    public int? PrintSeconds { get; set; }

    public long TriangleCount { get; set; }

    public Dimensions? Dimensions
    {
        get => _dimensions;
        set
        {
            _dimensions = value;
            SizeX = value?.X;
            SizeY = value?.Y;
            SizeZ = value?.Z;
        }
    }

    /// <summary>Copies of the dimensions, so that the list can be filtered by them.</summary>
    public double? SizeX { get; private set; }

    public double? SizeY { get; private set; }

    public double? SizeZ { get; private set; }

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

/// <summary>
/// A link for reading one model without an account. Only the hash of the secret is stored, so a copy of the database
/// does not give access; the link itself is shown once, when it is made.
/// </summary>
public sealed class ModelShare
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid FileId { get; init; }

    public required string TokenHash { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    public DateTime? ExpiresAtUtc { get; init; }
}
