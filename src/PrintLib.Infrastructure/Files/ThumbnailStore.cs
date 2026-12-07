using PrintLib.Application.Library;
using PrintLib.Application.Storage;

namespace PrintLib.Infrastructure.Files;

public sealed class ThumbnailStore(StorageLayout layout) : IThumbnailStore
{
    public async Task SaveAsync(Guid fileId, byte[] png, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(layout.ThumbnailPath);
        var temporary = Path.Combine(layout.ThumbnailPath, $".{Guid.NewGuid():N}.part");
        await File.WriteAllBytesAsync(temporary, png, cancellationToken);
        File.Move(temporary, PathOf(fileId), overwrite: true);
    }

    public Stream? OpenRead(Guid fileId) =>
        File.Exists(PathOf(fileId))
            ? new FileStream(PathOf(fileId), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 4096, true)
            : null;

    public void Delete(Guid fileId)
    {
        if (File.Exists(PathOf(fileId)))
        {
            File.Delete(PathOf(fileId));
        }
    }

    private string PathOf(Guid fileId) => Path.Combine(layout.ThumbnailPath, $"{fileId:N}.png");
}
