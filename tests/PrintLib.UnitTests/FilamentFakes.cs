using PrintLib.Application.Filaments;
using PrintLib.Domain.Filaments;

namespace PrintLib.UnitTests;

internal sealed class FakeFilamentRepository : IFilamentRepository
{
    private readonly List<Filament> _filaments = [];
    private readonly List<SpoolPhoto> _photos = [];
    private readonly List<FilamentSettings> _settings = [];

    public List<SpoolBooking> Bookings { get; } = [];

    public Task<IReadOnlyList<Filament>> ListAsync(Guid ownerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Filament>>([.. _filaments.Where(f => f.OwnerId == ownerId)]);

    public Task<Filament?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_filaments.SingleOrDefault(f => f.Id == id && f.OwnerId == ownerId));

    public Task<Spool?> FindSpoolAsync(Guid ownerId, Guid spoolId, CancellationToken cancellationToken) =>
        Task.FromResult(_filaments.Where(f => f.OwnerId == ownerId).SelectMany(f => f.Spools).SingleOrDefault(s => s.Id == spoolId));

    public Task<IReadOnlyList<SpoolBooking>> ListBookingsAsync(Guid spoolId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SpoolBooking>>([.. Bookings.Where(b => b.SpoolId == spoolId).Reverse()]);

    public Task<SpoolPhoto?> FindPhotoAsync(Guid spoolId, CancellationToken cancellationToken) =>
        Task.FromResult(_photos.SingleOrDefault(p => p.SpoolId == spoolId));

    public Task<FilamentSettings?> FindSettingsAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(_settings.SingleOrDefault(s => s.UserId == userId));

    public void Add(Filament filament) => _filaments.Add(filament);

    public void Add(Spool spool) => _filaments.Single(f => f.Id == spool.FilamentId).Spools.Add(spool);

    public void Add(SpoolBooking booking) => Bookings.Add(booking);

    public void Add(SpoolPhoto photo) => _photos.Add(photo);

    public void Add(FilamentSettings settings) => _settings.Add(settings);

    public void Remove(Filament filament) => _filaments.Remove(filament);

    public void Remove(Spool spool) => _filaments.Single(f => f.Id == spool.FilamentId).Spools.Remove(spool);

    public void Remove(SpoolPhoto photo) => _photos.Remove(photo);

    public Task SaveAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
