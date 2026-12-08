namespace PrintLib.Domain.Import;

/// <summary>An administrator allowed the user to import from this root.</summary>
public sealed class ImportGrant
{
    public required Guid UserId { get; init; }

    public required string RootKey { get; init; }
}

public enum DuplicateHandling
{
    /// <summary>Files whose content is already known are not imported.</summary>
    Skip,

    /// <summary>They are imported and get the tag <see cref="ImportSettings.DuplicateTag"/>.</summary>
    Mark,
}

public sealed record ImportSettings
{
    public const string DuplicateTag = "Duplikat";

    /// <summary>Levels below the chosen folder; null is unlimited.</summary>
    public int? MaximumDepth { get; init; }

    public bool ExcludeHidden { get; init; } = true;

    /// <summary>File and folder names to leave out; '*' and '?' are allowed.</summary>
    public IReadOnlyList<string> ExcludePatterns { get; init; } = [".git", "node_modules"];

    public bool FollowSymlinks { get; init; }

    public Guid? CategoryId { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public DuplicateHandling Duplicates { get; init; } = DuplicateHandling.Skip;
}

/// <summary>A directory that was imported before and can be scanned again.</summary>
public sealed class ImportSource
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    public required string RootKey { get; init; }

    /// <summary>Relative to the root; empty is the root itself.</summary>
    public required string Folder { get; init; }

    public required ImportSettings Settings { get; set; }

    public bool RescanEnabled { get; set; }

    public required DateTime LastRunUtc { get; set; }
}
