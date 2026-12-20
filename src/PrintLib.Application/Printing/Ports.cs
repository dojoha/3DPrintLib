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

    void Add(PrintJob job);

    void Remove(PrintJob job);

    Task SaveAsync(CancellationToken cancellationToken);
}
