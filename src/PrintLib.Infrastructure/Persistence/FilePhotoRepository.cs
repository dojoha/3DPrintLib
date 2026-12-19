using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class FilePhotoRepository(AppDbContext db) : IFilePhotoRepository
{
    public async Task<IReadOnlyList<PhotoInfo>> ListAsync(Guid fileId, CancellationToken cancellationToken)
    {
        var rows = await db.FilePhotos.AsNoTracking().Where(p => p.FileId == fileId)
            .OrderBy(p => p.CreatedAtUtc).ThenBy(p => p.Id)
            .Select(p => new { p.Id, p.CreatedAtUtc })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new PhotoInfo(r.Id, r.CreatedAtUtc))];
    }

    public Task<byte[]?> FindJpegAsync(Guid fileId, Guid photoId, CancellationToken cancellationToken) =>
        db.FilePhotos.AsNoTracking().Where(p => p.Id == photoId && p.FileId == fileId)
            .Select(p => p.Jpeg).FirstOrDefaultAsync(cancellationToken);

    public Task<FilePhoto?> FindAsync(Guid fileId, Guid photoId, CancellationToken cancellationToken) =>
        db.FilePhotos.SingleOrDefaultAsync(p => p.Id == photoId && p.FileId == fileId, cancellationToken);

    public Task<int> CountAsync(Guid fileId, CancellationToken cancellationToken) =>
        db.FilePhotos.CountAsync(p => p.FileId == fileId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountsAsync(
        IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken) =>
        await db.FilePhotos.AsNoTracking().Where(p => fileIds.Contains(p.FileId))
            .GroupBy(p => p.FileId)
            .Select(g => new { FileId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(r => r.FileId, r => r.Count, cancellationToken);

    public void Add(FilePhoto photo) => db.FilePhotos.Add(photo);

    public void Remove(FilePhoto photo) => db.FilePhotos.Remove(photo);

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
