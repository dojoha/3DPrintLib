using PrintLib.Domain.Printing;

namespace PrintLib.Application.Printing;

/// <summary>One finished print of a file, as far as the history needs it.</summary>
public sealed record FinishedPrint(Guid FileId, PrintJobStatus Status, DateTime AtUtc);

public interface IPrintJobRepository
{
    Task<PrintJob?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<PrintJob>> ListByFileAsync(Guid ownerId, Guid fileId, int count, CancellationToken cancellationToken);

    /// <summary>The finished prints (printed or aborted) of each file; files without any are left out.</summary>
    Task<IReadOnlyList<FinishedPrint>> ListFinishedAsync(Guid ownerId, IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken);

    /// <summary>Entered by the printer earlier, with the same key.</summary>
    Task<PrintJob?> FindByKeyAsync(Guid ownerId, string key, CancellationToken cancellationToken);

    /// <summary>With usage, newest first; prints from <paramref name="fromUtc"/> up to <paramref name="toUtc"/>.</summary>
    Task<IReadOnlyList<PrintJob>> ListInRangeAsync(Guid ownerId, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken);

    /// <summary>Prints that belong to no model yet, newest first.</summary>
    Task<IReadOnlyList<PrintJob>> ListUnassignedAsync(Guid ownerId, int count, CancellationToken cancellationToken);

    void Add(PrintJob job);

    void Remove(PrintJob job);

    Task SaveAsync(CancellationToken cancellationToken);
}

/// <summary>Whether a printer is watched and reachable; shown in the UI.</summary>
public interface IPrinterConnection
{
    bool IsConfigured { get; }

    bool IsConnected { get; }
}
