using System.Buffers;
using PrintLib.Application.Common;

namespace PrintLib.Application.Library;

/// <summary>Validation of client supplied paths. Only names that work on Linux and Windows are accepted.</summary>
public static class LibraryPath
{
    /// <summary>Limit of the indexed database column, minus the user folder.</summary>
    public const int MaximumLength = 500;

    private const int MaximumSegmentLength = 200;

    private static readonly SearchValues<char> Forbidden = SearchValues.Create("<>:\"|?*\0");

    private static readonly HashSet<string> Reserved = new(
        ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(0, 10).SelectMany(i => new[] { $"COM{i}", $"LPT{i}" })],
        StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns the folder with '/' separators; an empty string is the top folder.</summary>
    public static string Folder(string? folder)
    {
        var segments = (folder ?? string.Empty).Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        return Checked(string.Join('/', segments.Select(Segment)));
    }

    public static string FileName(string? name)
    {
        if (name is null || name.Contains('/', StringComparison.Ordinal) || name.Contains('\\', StringComparison.Ordinal))
        {
            throw Invalid(name);
        }

        return Segment(name);
    }

    public static string Combine(string folder, string name) =>
        Checked(folder.Length == 0 ? name : $"{folder}/{name}");

    /// <summary>"part.stl" becomes "part (2).stl".</summary>
    public static string Numbered(string name, int number) =>
        number < 2 ? name : $"{Path.GetFileNameWithoutExtension(name)} ({number}){Path.GetExtension(name)}";

    private static string Segment(string segment)
    {
        // Names starting with a dot are reserved for hidden and temporary files.
        if (segment.Length is 0 or > MaximumSegmentLength
            || segment.StartsWith('.')
            || segment.EndsWith('.') || segment.EndsWith(' ') || segment.StartsWith(' ')
            || segment.AsSpan().ContainsAny(Forbidden)
            || segment.Any(char.IsControl)
            || Reserved.Contains(segment.Split('.')[0]))
        {
            throw Invalid(segment);
        }

        return segment;
    }

    private static string Checked(string path) =>
        path.Length <= MaximumLength ? path : throw new AppException(ErrorKind.Invalid, "pathTooLong", "Der Pfad ist zu lang.");

    private static AppException Invalid(string? name) => new(ErrorKind.Invalid, "nameNotAllowed", $"'{name}' ist kein erlaubter Name.", new { name });
}
