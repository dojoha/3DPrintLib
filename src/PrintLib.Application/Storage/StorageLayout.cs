using System.Text.RegularExpressions;

namespace PrintLib.Application.Storage;

/// <summary>Parsed and validated view of <see cref="StorageOptions"/>.</summary>
public sealed partial record StorageLayout(StorageRoot Library, string ThumbnailPath, IReadOnlyList<StorageRoot> ImportRoots)
{
    private const string WritableSuffix = ":rw";

    /// <exception cref="FormatException">The configuration is incomplete or unsafe.</exception>
    public static StorageLayout Parse(StorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var library = new StorageRoot(StorageRoot.LibraryKey, Canonicalize(options.LibraryPath, "LIBRARY_PATH"), true);
        var thumbnails = Canonicalize(options.ThumbnailPath, "THUMBNAIL_PATH");
        var imports = options.ImportRoots
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ParseImportRoot)
            .ToList();

        var keys = new HashSet<string>(StringComparer.Ordinal) { StorageRoot.LibraryKey };
        if (imports.FirstOrDefault(root => !keys.Add(root.Key)) is { } duplicate)
        {
            throw new FormatException($"IMPORT_ROOTS: the name '{duplicate.Key}' is used twice or reserved.");
        }

        // Overlapping directories would let one user reach files of another one.
        string[] paths = [library.FullPath, thumbnails, .. imports.Select(root => root.FullPath)];
        for (var i = 0; i < paths.Length; i++)
        {
            for (var j = i + 1; j < paths.Length; j++)
            {
                if (Contains(paths[i], paths[j]) || Contains(paths[j], paths[i]))
                {
                    throw new FormatException($"Storage directories must not overlap: '{paths[i]}' and '{paths[j]}'.");
                }
            }
        }

        return new StorageLayout(library, thumbnails, imports);
    }

    private static StorageRoot ParseImportRoot(string entry)
    {
        var separator = entry.IndexOf('=', StringComparison.Ordinal);
        var key = separator > 0 ? entry[..separator].Trim() : string.Empty;
        if (!KeyPattern().IsMatch(key))
        {
            throw new FormatException($"IMPORT_ROOTS: '{entry}' needs the form name=/path (name: a-z, 0-9, '-', '_').");
        }

        var path = entry[(separator + 1)..].Trim();
        var writable = path.EndsWith(WritableSuffix, StringComparison.OrdinalIgnoreCase);
        if (writable)
        {
            path = path[..^WritableSuffix.Length];
        }

        return new StorageRoot(key, Canonicalize(path, "IMPORT_ROOTS"), writable);
    }

    private static string Canonicalize(string path, string setting)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            throw new FormatException($"{setting}: '{path}' is not an absolute path.");
        }

        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    // Case-insensitive on purpose: rejecting one configuration too many is the safe direction.
    private static bool Contains(string parent, string child) =>
        string.Equals(parent, child, StringComparison.OrdinalIgnoreCase)
        || child.StartsWith(
            Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("^[a-z0-9_-]{1,64}$")]
    private static partial Regex KeyPattern();
}
