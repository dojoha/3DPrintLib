using PrintLib.Domain.Filaments;

namespace PrintLib.Application.Filaments;

/// <summary>All queries are restricted to one owner.</summary>
public interface IFilamentRepository
{
    /// <summary>With spools.</summary>
    Task<IReadOnlyList<Filament>> ListAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>With spools.</summary>
    Task<Filament?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken);

    Task<Spool?> FindSpoolAsync(Guid ownerId, Guid spoolId, CancellationToken cancellationToken);

    /// <summary>Newest first. The spool must have been checked for its owner.</summary>
    Task<IReadOnlyList<SpoolBooking>> ListBookingsAsync(Guid spoolId, CancellationToken cancellationToken);

    Task<SpoolPhoto?> FindPhotoAsync(Guid spoolId, CancellationToken cancellationToken);

    Task<FilamentSettings?> FindSettingsAsync(Guid userId, CancellationToken cancellationToken);

    void Add(Filament filament);

    void Add(Spool spool);

    void Add(SpoolBooking booking);

    void Add(SpoolPhoto photo);

    void Add(FilamentSettings settings);

    void Remove(Filament filament);

    void Remove(Spool spool);

    void Remove(SpoolPhoto photo);

    Task SaveAsync(CancellationToken cancellationToken);
}
