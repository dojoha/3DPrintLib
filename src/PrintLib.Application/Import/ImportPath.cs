using PrintLib.Application.Common;
using PrintLib.Application.Storage;

namespace PrintLib.Application.Import;

/// <summary>Makes sure that a requested directory lies inside a model folder.</summary>
public static class ImportPath
{
    /// <summary>Returns the folder relative to the root with '/' separators; empty is the root itself.</summary>
    public static string Folder(StorageRoot root, string? folder)
    {
        ArgumentNullException.ThrowIfNull(root);
        var requested = folder ?? string.Empty;
        if (requested.Contains('\0', StringComparison.Ordinal))
        {
            throw Outside();
        }

        // GetFullPath resolves "..", an absolute path replaces the root and is caught below.
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(root.FullPath, requested)));
        if (full == root.FullPath)
        {
            return string.Empty;
        }

        var prefix = Path.EndsInDirectorySeparator(root.FullPath) ? root.FullPath : root.FullPath + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, StringComparison.Ordinal)
            ? full[prefix.Length..].Replace(Path.DirectorySeparatorChar, '/')
            : throw Outside();
    }

    private static AppException Outside() =>
        new(ErrorKind.Forbidden, "importOutside", "Das Verzeichnis liegt außerhalb des erlaubten Modell-Verzeichnisses.");
}
