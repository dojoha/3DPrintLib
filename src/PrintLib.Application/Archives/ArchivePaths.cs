namespace PrintLib.Application.Archives;

/// <summary>A checked path inside an archive.</summary>
public sealed record ArchivePath(string Folder, string Name)
{
    public string Full => Folder.Length == 0 ? Name : $"{Folder}/{Name}";
}

/// <summary>Rules for the paths and names that come out of an archive.</summary>
public static class ArchivePaths
{
    private static readonly string[] ArchiveExtensions = [".zip", ".rar", ".7z"];

    private static readonly string[] ModelExtensions = [".stl", ".3mf", ".gcode", ".scad"];

    private static readonly HashSet<string> JunkNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".DS_Store", "Thumbs.db", "desktop.ini",
    };

    public static bool IsArchive(string fileName) =>
        ArchiveExtensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase);

    public static bool IsModel(string name) =>
        ModelExtensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The path with '/' separators, or null if it must not be used: absolute paths, "..", and drive letters
    /// could write outside the target folder.
    /// </summary>
    public static ArchivePath? Normalize(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var unified = path.Replace('\\', '/');
        if (unified.StartsWith('/') || (unified.Length > 1 && unified[1] == ':'))
        {
            return null;
        }

        var segments = unified.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(s => s is "." or ".."))
        {
            return null;
        }

        return new ArchivePath(string.Join('/', segments[..^1]), segments[^1]);
    }

    /// <summary>Files that operating systems add; they are neither models nor part of the project.</summary>
    public static bool IsJunk(ArchivePath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return JunkNames.Contains(path.Name)
            || path.Full.StartsWith("__MACOSX/", StringComparison.Ordinal)
            || path.Name.StartsWith("._", StringComparison.Ordinal);
    }

    /// <summary>
    /// Archives often hold everything in one folder of the same name; that folder is dropped,
    /// as the archive gets a folder of its own anyway.
    /// </summary>
    public static IReadOnlyList<ArchivePath> StripCommonRoot(IReadOnlyList<ArchivePath> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (paths.Count == 0 || paths.Any(p => p.Folder.Length == 0))
        {
            return paths;
        }

        var root = paths[0].Folder.Split('/')[0];
        if (!paths.All(p => p.Folder.Split('/')[0] == root))
        {
            return paths;
        }

        return [.. paths.Select(p => p with { Folder = p.Folder.Length == root.Length ? string.Empty : p.Folder[(root.Length + 1)..] })];
    }

    /// <summary>A folder name from the file name of the archive: no extension and only characters every system accepts.</summary>
    public static string FolderName(string archiveFileName)
    {
        ArgumentNullException.ThrowIfNull(archiveFileName);
        // Not Path.*: it treats ":" as a separator on Windows only.
        var last = archiveFileName.Replace('\\', '/').Split('/')[^1];
        var dot = last.LastIndexOf('.');
        var stem = dot > 0 ? last[..dot] : last;
        var cleaned = new string([.. stem.Select(c => c is '<' or '>' or ':' or '"' or '|' or '?' or '*' or '/' or '\\' || char.IsControl(c) ? '_' : c)])
            .Trim().TrimStart('.').TrimEnd('.', ' ');
        if (cleaned.Length > 100)
        {
            cleaned = cleaned[..100].TrimEnd('.', ' ');
        }

        var reserved = cleaned.Split('.')[0].ToUpperInvariant();
        return cleaned.Length == 0 || reserved is "CON" or "PRN" or "AUX" or "NUL"
            || (reserved.Length == 4 && (reserved.StartsWith("COM", StringComparison.Ordinal) || reserved.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(reserved[3]))
            ? "Archiv"
            : cleaned;
    }

    /// <summary>"name" becomes "name (2)", "name (3)", ...</summary>
    public static string Numbered(string name, int number) => number < 2 ? name : $"{name} ({number})";
}
