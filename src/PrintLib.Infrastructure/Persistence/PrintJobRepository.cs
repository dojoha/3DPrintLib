using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Common;
using PrintLib.Application.Printing;
using PrintLib.Domain.Filaments;
using PrintLib.Domain.Printing;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class PrintJobRepository(AppDbContext db) : IPrintJobRepository
{
    private IQueryable<PrintJob> Jobs => db.PrintJobs.Include(j => j.Slots);

    public Task<PrintJob?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
        Jobs.SingleOrDefaultAsync(j => j.Id == id && j.OwnerId == ownerId, cancellationToken);

    public async Task<IReadOnlyList<PrintJob>> ListAsync(Guid ownerId, int count, CancellationToken cancellationToken) =>
        await Jobs.Where(j => j.OwnerId == ownerId).OrderByDescending(j => j.CreatedAtUtc).Take(count)
            .ToListAsync(cancellationToken);

    public Task<PrintJob?> FindByCodeAsync(Guid? ownerId, string code, CancellationToken cancellationToken) =>
        Jobs.Where(j => j.Code == code && (ownerId == null || j.OwnerId == ownerId))
            .OrderByDescending(j => j.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<PrintJob?> FindByNameAsync(Guid ownerId, string projectName, CancellationToken cancellationToken) =>
        Jobs.Where(j => j.OwnerId == ownerId && j.ProjectName == projectName)
            .OrderByDescending(j => j.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PrintJob>> ListByFileAsync(
        Guid ownerId, Guid fileId, int count, CancellationToken cancellationToken) =>
        await Jobs.Where(j => j.OwnerId == ownerId && j.FileId == fileId)
            .OrderByDescending(j => j.CreatedAtUtc).Take(count)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<FinishedPrint>> ListFinishedAsync(
        Guid ownerId, IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken)
    {
        var rows = await db.PrintJobs.AsNoTracking()
            .Where(j => j.OwnerId == ownerId && j.FileId != null && fileIds.Contains(j.FileId.Value)
                && (j.Status == PrintJobStatus.Printed || j.Status == PrintJobStatus.Aborted))
            .Select(j => new { FileId = j.FileId!.Value, j.Status, At = j.FinishedAtUtc ?? j.CreatedAtUtc })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new FinishedPrint(r.FileId, r.Status, r.At))];
    }

    public async Task<IReadOnlyList<PrintJob>> ListPrintingAsync(CancellationToken cancellationToken) =>
        await Jobs.Where(j => j.Status == PrintJobStatus.Printing).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SpoolBooking>> ListBookingsAsync(Guid jobId, CancellationToken cancellationToken) =>
        await db.SpoolBookings.AsNoTracking().Where(b => b.JobId == jobId).OrderBy(b => b.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<SlicerToken?> FindTokenAsync(Guid userId, CancellationToken cancellationToken) =>
        db.SlicerTokens.SingleOrDefaultAsync(t => t.UserId == userId, cancellationToken);

    public Task<SlicerToken?> FindTokenByHashAsync(string hash, CancellationToken cancellationToken) =>
        db.SlicerTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

    public void Add(PrintJob job) => db.PrintJobs.Add(job);

    // Explicitly, because an id that is already set would otherwise count as an existing row.
    public void Add(PrintJobSlot slot) => db.PrintJobSlots.Add(slot);

    public void Add(SlicerToken token) => db.SlicerTokens.Add(token);

    public void Remove(PrintJob job) => db.PrintJobs.Remove(job);

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException(ErrorKind.Conflict, "jobChanged", "Der Druckjob wurde gleichzeitig geändert. Bitte neu laden.");
        }
    }
}
