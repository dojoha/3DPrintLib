using System.Security.Cryptography;
using PrintLib.Application.Common;
using PrintLib.Application.Library;
using PrintLib.Application.Storage;

namespace PrintLib.Infrastructure.Files;

public sealed class FileStorage(StorageLayout layout) : IFileStorage
{
    private const int MaximumNameAttempts = 1000;

    public bool IsWritable(string rootKey) => Root(rootKey).IsWritable;

    public async Task<IStagedFile> StageAsync(
        string rootKey, string userFolder, Stream content, long maximumBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var folder = Resolve(rootKey, userFolder);
        Directory.CreateDirectory(folder);

        // In the target file system, so that the final move is atomic.
        var path = Path.Combine(folder, $".upload-{Guid.NewGuid():N}.part");
        var completed = false;
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long length = 0;
            await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, true))
            {
                var buffer = new byte[1 << 16];
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    length += read;
                    if (length > maximumBytes)
                    {
                        throw new AppException(ErrorKind.Invalid, "fileTooLarge", "Die Datei ist größer als erlaubt.");
                    }

                    hash.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            completed = true;
            return new StagedFile(this, rootKey, path, length, Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
        finally
        {
            if (!completed)
            {
                File.Delete(path);
            }
        }
    }

    public bool FolderExists(string rootKey, string relativePath) => Directory.Exists(Resolve(rootKey, relativePath));

    public void DeleteFolder(string rootKey, string relativePath)
    {
        var path = Resolve(rootKey, relativePath);
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    public Stream? OpenRead(string rootKey, string relativePath)
    {
        var path = Resolve(rootKey, relativePath);
        return File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, true)
            : null;
    }

    public string Move(string rootKey, string relativePath, string targetFolder, string fileName)
    {
        var source = Resolve(rootKey, relativePath);
        if (!File.Exists(source))
        {
            throw new AppException(ErrorKind.NotFound, "fileGone", "Die Datei ist nicht mehr vorhanden.");
        }

        return MoveWithoutOverwrite(rootKey, source, targetFolder, fileName);
    }

    public void Delete(string rootKey, string relativePath)
    {
        var path = Resolve(rootKey, relativePath);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string MoveWithoutOverwrite(string rootKey, string source, string folder, string fileName)
    {
        Directory.CreateDirectory(Resolve(rootKey, folder));
        for (var number = 1; number <= MaximumNameAttempts; number++)
        {
            var name = LibraryPath.Numbered(fileName, number);
            var relative = folder.Length == 0 ? name : $"{folder}/{name}";
            var target = Resolve(rootKey, relative);
            if (Path.Exists(target))
            {
                continue;
            }

            try
            {
                File.Move(source, target, overwrite: false);
                return relative;
            }
            catch (IOException) when (Path.Exists(target))
            {
                // Somebody else took the name in the meantime.
            }
        }

        throw new AppException(ErrorKind.Conflict, "tooManySameName", "Es gibt zu viele Dateien mit diesem Namen.");
    }

    private StorageRoot Root(string rootKey) =>
        rootKey == StorageRoot.LibraryKey
            ? layout.Library
            : layout.ImportRoots.FirstOrDefault(r => r.Key == rootKey)
                ?? throw new AppException(ErrorKind.NotFound, "rootGone", $"Das Verzeichnis '{rootKey}' ist nicht mehr konfiguriert.", new { root = rootKey });

    /// <summary>The only place that turns a relative path into a full one.</summary>
    private string Resolve(string rootKey, string relativePath)
    {
        var root = Root(rootKey).FullPath;
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(root, relativePath)));
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        if (full != root && !full.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw new AppException(ErrorKind.Forbidden, "outsideRoot", "Der Pfad liegt außerhalb des erlaubten Verzeichnisses.");
        }

        // A symbolic link below the root could point anywhere.
        for (var current = full; current is not null && current.Length > root.Length; current = Path.GetDirectoryName(current))
        {
            if (new FileInfo(current).LinkTarget is not null)
            {
                throw new AppException(ErrorKind.Forbidden, "symlinksNotFollowed", "Symbolische Links werden nicht verfolgt.");
            }
        }

        return full;
    }

    private sealed class StagedFile(FileStorage storage, string rootKey, string path, long length, string sha256) : IStagedFile
    {
        public long Length => length;

        public string Sha256 => sha256;

        public Stream OpenRead() => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);

        public string Commit(string folder, string fileName) => storage.MoveWithoutOverwrite(rootKey, path, folder, fileName);

        public ValueTask DisposeAsync()
        {
            // After a commit nothing is left under the temporary name.
            File.Delete(path);
            return ValueTask.CompletedTask;
        }
    }
}
