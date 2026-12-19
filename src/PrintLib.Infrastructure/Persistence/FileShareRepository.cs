using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class FileShareRepository(AppDbContext db) : IFileShareRepository
{
    public async Task<IReadOnlyList<ModelShare>> ListAsync(Guid fileId, CancellationToken cancellationToken) =>
        await db.ModelShares.AsNoTracking().Where(s => s.FileId == fileId)
            .OrderBy(s => s.CreatedAtUtc).ThenBy(s => s.Id).ToListAsync(cancellationToken);

    public Task<ModelShare?> FindAsync(Guid fileId, Guid shareId, CancellationToken cancellationToken) =>
        db.ModelShares.SingleOrDefaultAsync(s => s.Id == shareId && s.FileId == fileId, cancellationToken);

    public Task<ModelShare?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.ModelShares.AsNoTracking().SingleOrDefaultAsync(s => s.TokenHash == tokenHash, cancellationToken);

    public Task<LibraryFile?> FindFileAsync(Guid fileId, CancellationToken cancellationToken) =>
        db.Files.AsNoTracking().Include(f => f.Tags).SingleOrDefaultAsync(f => f.Id == fileId, cancellationToken);

    public void Add(ModelShare share) => db.ModelShares.Add(share);

    public void Remove(ModelShare share) => db.ModelShares.Remove(share);

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
