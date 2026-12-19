using PrintLib.Application.Common;
using PrintLib.Domain.Library;

namespace PrintLib.Application.Library;

public sealed record PhotoInfo(Guid Id, DateTime CreatedAtUtc);

public interface IFilePhotoRepository
{
    /// <summary>Without the pictures themselves; oldest first.</summary>
    Task<IReadOnlyList<PhotoInfo>> ListAsync(Guid fileId, CancellationToken cancellationToken);

    Task<byte[]?> FindJpegAsync(Guid fileId, Guid photoId, CancellationToken cancellationToken);

    Task<FilePhoto?> FindAsync(Guid fileId, Guid photoId, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid fileId, CancellationToken cancellationToken);

    /// <summary>The number of photos for each of the files; files without photos are left out.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountsAsync(IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken);

    void Add(FilePhoto photo);

    void Remove(FilePhoto photo);

    Task SaveAsync(CancellationToken cancellationToken);
}

/// <summary>Pictures of finished prints. They belong to the entry of the owner, and are removed with it.</summary>
public sealed class FilePhotoService(
    IFilePhotoRepository photos, ILibraryRepository library, ICurrentUser currentUser, TimeProvider time)
{
    public const int MaximumBytes = 2 * 1024 * 1024;
    public const int MaximumPerFile = 12;

    private Guid Owner => currentUser.Id;

    public async Task<IReadOnlyList<PhotoInfo>> ListAsync(Guid fileId, CancellationToken cancellationToken)
    {
        await EnsureFileAsync(fileId, cancellationToken);
        return await photos.ListAsync(fileId, cancellationToken);
    }

    public async Task<PhotoInfo> AddAsync(Guid fileId, byte[] jpeg, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(jpeg);
        await EnsureFileAsync(fileId, cancellationToken);
        if (jpeg.Length is < 4 or > MaximumBytes || jpeg[0] != 0xFF || jpeg[1] != 0xD8 || jpeg[2] != 0xFF)
        {
            throw new AppException(ErrorKind.Invalid, "photoInvalid", "Das Foto muss ein JPEG bis 2 MB sein.");
        }

        if (await photos.CountAsync(fileId, cancellationToken) >= MaximumPerFile)
        {
            throw new AppException(ErrorKind.Invalid, "tooManyPhotos", $"Höchstens {MaximumPerFile} Fotos je Modell.", new { max = MaximumPerFile });
        }

        var photo = new FilePhoto { FileId = fileId, Jpeg = jpeg, CreatedAtUtc = time.GetUtcNow().UtcDateTime };
        photos.Add(photo);
        await photos.SaveAsync(cancellationToken);
        return new PhotoInfo(photo.Id, photo.CreatedAtUtc);
    }

    public async Task<byte[]> GetAsync(Guid fileId, Guid photoId, CancellationToken cancellationToken)
    {
        await EnsureFileAsync(fileId, cancellationToken);
        return await photos.FindJpegAsync(fileId, photoId, cancellationToken)
            ?? throw new AppException(ErrorKind.NotFound, "photoMissing", "Dieses Foto gibt es nicht.");
    }

    public async Task DeleteAsync(Guid fileId, Guid photoId, CancellationToken cancellationToken)
    {
        await EnsureFileAsync(fileId, cancellationToken);
        if (await photos.FindAsync(fileId, photoId, cancellationToken) is { } photo)
        {
            photos.Remove(photo);
            await photos.SaveAsync(cancellationToken);
        }
    }

    public Task<IReadOnlyDictionary<Guid, int>> CountsAsync(IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken) =>
        photos.CountsAsync(fileIds, cancellationToken);

    private async Task EnsureFileAsync(Guid fileId, CancellationToken cancellationToken)
    {
        if (await library.FindAsync(Owner, fileId, cancellationToken) is null)
        {
            throw new AppException(ErrorKind.NotFound, "fileNotFound", "Datei nicht gefunden.");
        }
    }
}
