using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Filaments;
using PrintLib.Domain.Filaments;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class FilamentRepository(AppDbContext db) : IFilamentRepository
{
    public async Task<IReadOnlyList<Filament>> ListAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await db.Filaments.Where(f => f.OwnerId == ownerId)
            .Include(f => f.Spools.OrderBy(s => s.CreatedAtUtc).ThenBy(s => s.Id))
            .OrderBy(f => f.Material).ThenBy(f => f.ColorName)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

    public Task<Filament?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
        db.Filaments.Include(f => f.Spools).SingleOrDefaultAsync(f => f.Id == id && f.OwnerId == ownerId, cancellationToken);

    public Task<Spool?> FindSpoolAsync(Guid ownerId, Guid spoolId, CancellationToken cancellationToken) =>
        db.Spools.SingleOrDefaultAsync(
            s => s.Id == spoolId && db.Filaments.Any(f => f.Id == s.FilamentId && f.OwnerId == ownerId), cancellationToken);

    public async Task<IReadOnlyList<SpoolBooking>> ListBookingsAsync(Guid spoolId, CancellationToken cancellationToken) =>
        await db.SpoolBookings.AsNoTracking().Where(b => b.SpoolId == spoolId)
            .OrderByDescending(b => b.CreatedAtUtc).ThenByDescending(b => b.Id)
            .ToListAsync(cancellationToken);

    public Task<SpoolPhoto?> FindPhotoAsync(Guid spoolId, CancellationToken cancellationToken) =>
        db.SpoolPhotos.SingleOrDefaultAsync(p => p.SpoolId == spoolId, cancellationToken);

    public Task<FilamentSettings?> FindSettingsAsync(Guid userId, CancellationToken cancellationToken) =>
        db.FilamentSettings.SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);

    public void Add(Filament filament) => db.Filaments.Add(filament);

    public void Add(Spool spool) => db.Spools.Add(spool);

    public void Add(SpoolBooking booking) => db.SpoolBookings.Add(booking);

    public void Add(SpoolPhoto photo) => db.SpoolPhotos.Add(photo);

    public void Add(FilamentSettings settings) => db.FilamentSettings.Add(settings);

    public void Remove(Filament filament) => db.Filaments.Remove(filament);

    public void Remove(Spool spool) => db.Spools.Remove(spool);

    public void Remove(SpoolPhoto photo) => db.SpoolPhotos.Remove(photo);

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
