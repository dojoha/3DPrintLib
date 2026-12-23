using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Processing;
using PrintLib.Domain.Library;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class ThumbnailBacklog(AppDbContext db) : IThumbnailBacklog
{
    public async Task<IReadOnlyList<PendingThumbnail>> NextAsync(
        DateTime after, long maximumBytes, int count, CancellationToken cancellationToken) =>
        await Pending(maximumBytes)
            .Where(f => f.CreatedAtUtc > after)
            .OrderBy(f => f.CreatedAtUtc)
            .Take(count)
            .Select(f => new PendingThumbnail(f.Id, f.RootKey, f.RelativePath, f.Format, f.SizeBytes, f.CreatedAtUtc))
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(Guid ownerId, long maximumBytes, CancellationToken cancellationToken) =>
        Pending(maximumBytes).CountAsync(f => f.OwnerId == ownerId, cancellationToken);

    // Single statements, so that a change by the user at the same time is not overwritten.
    public async Task<bool> CompleteAsync(Guid id, string version, CancellationToken cancellationToken) =>
        await db.Files.Where(f => f.Id == id && f.ThumbnailVersion == null)
            .ExecuteUpdateAsync(set => set.SetProperty(f => f.ThumbnailVersion, version), cancellationToken) > 0;

    public Task FailAsync(Guid id, CancellationToken cancellationToken) =>
        db.Files.Where(f => f.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(f => f.ThumbnailFailed, true), cancellationToken);

    private IQueryable<LibraryFile> Pending(long maximumBytes) =>
        db.Files.AsNoTracking().Where(f => f.ThumbnailVersion == null && !f.ThumbnailFailed && f.Format != ModelFormat.Gcode && f.Format != ModelFormat.Scad
            && f.Status == FileStatus.Available && f.SizeBytes <= maximumBytes);
}
