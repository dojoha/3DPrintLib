using PrintLib.Domain.Filaments;
using PrintLib.Domain.Printing;

namespace PrintLib.Application.Printing;

public enum AbortBooking
{
    /// <summary>Book the share that corresponds to the reported progress.</summary>
    Proportional,

    /// <summary>Book nothing and ask the user.</summary>
    Ask,
}

public sealed class PrintingOptions
{
    /// <summary>Environment variable PRINT_ABORT_BOOKING.</summary>
    public AbortBooking AbortBooking { get; set; } = AbortBooking.Proportional;

    /// <summary>Environment variable SLICER_NAME_PATTERN; the first group is the code of the job.</summary>
    public string NamePattern { get; set; } = JobCode.DefaultPattern;
}

/// <summary>A filament as the project defines it.</summary>
public sealed record ProjectFilament(string Material, string ColorHex);

public interface IProjectReader
{
    /// <summary>Empty if the project says nothing about its filaments.</summary>
    IReadOnlyList<ProjectFilament> ReadFilaments(Stream content);
}

/// <summary>One finished print of a file, as far as the history needs it.</summary>
public sealed record FinishedPrint(Guid FileId, PrintJobStatus Status, DateTime AtUtc);

/// <summary>Jobs always come with their slots.</summary>
public interface IPrintJobRepository
{
    Task<PrintJob?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<PrintJob>> ListAsync(Guid ownerId, int count, CancellationToken cancellationToken);

    /// <summary>The newest job with this code, of one user or of anybody.</summary>
    Task<PrintJob?> FindByCodeAsync(Guid? ownerId, string code, CancellationToken cancellationToken);

    /// <summary>The newest job of the user for a project of this name.</summary>
    Task<PrintJob?> FindByNameAsync(Guid ownerId, string projectName, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<PrintJob>> ListByFileAsync(Guid ownerId, Guid fileId, int count, CancellationToken cancellationToken);

    /// <summary>The finished prints (printed or aborted) of each file; files without any are left out.</summary>
    Task<IReadOnlyList<FinishedPrint>> ListFinishedAsync(Guid ownerId, IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<PrintJob>> ListPrintingAsync(CancellationToken cancellationToken);

    /// <summary>The bookings that belong to a job, oldest first.</summary>
    Task<IReadOnlyList<SpoolBooking>> ListBookingsAsync(Guid jobId, CancellationToken cancellationToken);

    Task<SlicerToken?> FindTokenAsync(Guid userId, CancellationToken cancellationToken);

    Task<SlicerToken?> FindTokenByHashAsync(string hash, CancellationToken cancellationToken);

    void Add(PrintJob job);

    void Add(PrintJobSlot slot);

    void Add(SlicerToken token);

    void Remove(PrintJob job);

    /// <summary>Saves everything of the current scope, including spools and bookings.</summary>
    Task SaveAsync(CancellationToken cancellationToken);
}

public interface IPrinterConnection
{
    bool IsConfigured { get; }

    bool IsConnected { get; }
}
