using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Printing;
using PrintLib.Domain.Printing;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class PrintJobRepository(AppDbContext db) : IPrintJobRepository
{
    public Task<PrintJob?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
        db.PrintJobs.Include(j => j.Usage).SingleOrDefaultAsync(j => j.Id == id && j.OwnerId == ownerId, cancellationToken);

    public async Task<IReadOnlyList<PrintJob>> ListByFileAsync(
        Guid ownerId, Guid fileId, int count, CancellationToken cancellationToken) =>
        await db.PrintJobs.Include(j => j.Usage).Where(j => j.OwnerId == ownerId && j.FileId == fileId)
            .OrderByDescending(j => j.CreatedAtUtc).Take(count)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<FinishedPrint>> ListFinishedAsync(
        Guid ownerId, IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken)
    {
        var rows = await db.PrintJobs.AsNoTracking()
            .Where(j => j.OwnerId == ownerId && j.FileId != null && fileIds.Contains(j.FileId.Value))
            .Select(j => new { FileId = j.FileId!.Value, j.Status, At = j.FinishedAtUtc ?? j.CreatedAtUtc })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new FinishedPrint(r.FileId, r.Status, r.At))];
    }

    public Task<PrintJob?> FindByKeyAsync(Guid ownerId, string key, CancellationToken cancellationToken) =>
        db.PrintJobs.Include(j => j.Usage).SingleOrDefaultAsync(j => j.OwnerId == ownerId && j.ExternalKey == key, cancellationToken);

    public async Task<IReadOnlyList<PrintJob>> ListInRangeAsync(
        Guid ownerId, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        var query = db.PrintJobs.AsNoTracking().Include(j => j.Usage).Where(j => j.OwnerId == ownerId);
        if (fromUtc is { } from)
        {
            query = query.Where(j => (j.FinishedAtUtc ?? j.CreatedAtUtc) >= from);
        }

        if (toUtc is { } to)
        {
            query = query.Where(j => (j.FinishedAtUtc ?? j.CreatedAtUtc) < to);
        }

        return await query.OrderByDescending(j => j.FinishedAtUtc ?? j.CreatedAtUtc).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PrintJob>> ListUnassignedAsync(Guid ownerId, int count, CancellationToken cancellationToken) =>
        await db.PrintJobs.Include(j => j.Usage)
            .Where(j => j.OwnerId == ownerId && j.FileId == null)
            .OrderByDescending(j => j.CreatedAtUtc).Take(count)
            .ToListAsync(cancellationToken);

    public void Add(PrintJob job) => db.PrintJobs.Add(job);

    public void Remove(PrintJob job) => db.PrintJobs.Remove(job);

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
