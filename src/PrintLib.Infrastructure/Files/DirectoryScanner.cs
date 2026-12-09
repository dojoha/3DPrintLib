using System.IO.Enumeration;
using PrintLib.Application.Common;
using PrintLib.Application.Import;
using PrintLib.Application.Storage;
using PrintLib.Domain.Import;

namespace PrintLib.Infrastructure.Files;

/// <summary>
/// Finds model files below an import root. A followed symbolic link is only accepted if its target lies in the same
/// root, and the target path is what gets referenced. So nothing outside the root is ever read.
/// </summary>
public sealed class DirectoryScanner : IDirectoryScanner
{
    public IReadOnlyList<ScanItem> Scan(
        StorageRoot root, string folder, ImportSettings settings, IReadOnlySet<string> extensions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(extensions);

        var start = Existing(root, folder);
        var found = new SortedDictionary<string, ScanItem>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<(DirectoryInfo Directory, int Depth)>();
        pending.Enqueue((start, 0));

        while (pending.TryDequeue(out var next))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!visited.Add(next.Directory.FullName))
            {
                continue;
            }

            List<FileSystemInfo> entries;
            try
            {
                entries = [.. next.Directory.EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal)];
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Add(found, root, next.Directory, new Localized("directoryUnreadable", ErrorArgs.From(null)));
                continue;
            }

            foreach (var entry in entries)
            {
                if (IsExcluded(entry, settings))
                {
                    continue;
                }

                var target = entry;
                if (entry.LinkTarget is not null)
                {
                    if (!settings.FollowSymlinks)
                    {
                        continue;
                    }

                    if (Follow(root, entry) is not { } resolved)
                    {
                        Add(found, root, entry, new Localized("symlinkOutside", ErrorArgs.From(null)));
                        continue;
                    }

                    target = resolved;
                }

                if (target is DirectoryInfo directory)
                {
                    if (settings.MaximumDepth is not { } maximum || next.Depth < maximum)
                    {
                        pending.Enqueue((directory, next.Depth + 1));
                    }
                }
                else if (extensions.Contains(target.Extension.ToLowerInvariant()))
                {
                    // A backslash is a valid character on Linux but would be read as a separator elsewhere.
                    var bad = OperatingSystem.IsWindows() || !target.Name.Contains('\\', StringComparison.Ordinal)
                        ? null
                        : new Localized("backslashInName", ErrorArgs.From(null));
                    Add(found, root, target, bad);
                }
            }
        }

        return [.. found.Values];
    }

    public IReadOnlyList<string> ListFolders(StorageRoot root, string folder)
    {
        ArgumentNullException.ThrowIfNull(root);
        try
        {
            return [.. Existing(root, folder).EnumerateDirectories()
                .Where(d => d.LinkTarget is null && !IsHidden(d))
                .Select(d => d.Name)
                .Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new AppException(ErrorKind.Invalid, "directoryUnreadable", "Das Verzeichnis konnte nicht gelesen werden.");
        }
    }

    private static DirectoryInfo Existing(StorageRoot root, string folder)
    {
        var directory = new DirectoryInfo(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(root.FullPath, ImportPath.Folder(root, folder)))));
        if (!directory.Exists)
        {
            throw new AppException(ErrorKind.NotFound, "directoryMissing", "Das Verzeichnis gibt es nicht.");
        }

        return PassesLink(root, directory.FullName)
            ? throw new AppException(ErrorKind.Forbidden, "directorySymlink", "Das Verzeichnis ist über einen symbolischen Link erreichbar.")
            : directory;
    }

    private static bool PassesLink(StorageRoot root, string path)
    {
        for (var current = path; current is not null && current.Length > root.FullPath.Length; current = Path.GetDirectoryName(current))
        {
            if (new FileInfo(current).LinkTarget is not null)
            {
                return true;
            }
        }

        return false;
    }

    private static FileSystemInfo? Follow(StorageRoot root, FileSystemInfo link)
    {
        try
        {
            if (link.ResolveLinkTarget(returnFinalTarget: true) is not { Exists: true } target)
            {
                return null;
            }

            var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target.FullName));
            var prefix = Path.EndsInDirectorySeparator(root.FullPath) ? root.FullPath : root.FullPath + Path.DirectorySeparatorChar;
            var inside = path == root.FullPath || path.StartsWith(prefix, StringComparison.Ordinal);
            if (!inside || PassesLink(root, path))
            {
                return null;
            }

            return Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
        }
        catch (IOException)
        {
            // Links that point to each other.
            return null;
        }
    }

    private static bool IsHidden(FileSystemInfo entry) =>
        entry.Name.StartsWith('.')
        || (entry.LinkTarget is null && entry.Attributes.HasFlag(FileAttributes.Hidden));

    private static bool IsExcluded(FileSystemInfo entry, ImportSettings settings) =>
        (settings.ExcludeHidden && IsHidden(entry))
        || settings.ExcludePatterns.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, entry.Name));

    private static void Add(SortedDictionary<string, ScanItem> found, StorageRoot root, FileSystemInfo entry, Localized? problem)
    {
        var relative = Path.GetRelativePath(root.FullPath, entry.FullName).Replace(Path.DirectorySeparatorChar, '/');
        found[relative] = new ScanItem(relative, problem);
    }
}
