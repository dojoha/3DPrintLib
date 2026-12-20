using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Printing;
using PrintLib.Domain.Printing;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class PrintJobRepository(AppDbContext db) : IPrintJobRepository
{
    public Task<PrintJob?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
        db.PrintJobs.SingleOrDefaultAsync(j => j.Id == id && j.OwnerId == ownerId, cancellationToken);

    public async Task<IReadOnlyList<PrintJob>> ListByFileAsync(
        Guid ownerId, Guid fileId, int count, CancellationToken cancellationToken) =>
        await db.PrintJobs.Where(j => j.OwnerId == ownerId && j.FileId == fileId)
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

    public void Add(PrintJob job) => db.PrintJobs.Add(job);

    public void Remove(PrintJob job) => db.PrintJobs.Remove(job);

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
