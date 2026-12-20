namespace PrintLib.Domain.Printing;

public enum PrintJobStatus
{
    /// <summary>The print worked.</summary>
    Printed,

    /// <summary>The print failed or was cancelled.</summary>
    Aborted,
}

/// <summary>One print of a model, as the history of the model lists it. The user enters it by hand.</summary>
public sealed class PrintJob
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    /// <summary>Null once the file was removed from the library.</summary>
    public Guid? FileId { get; set; }

    /// <summary>The name of the file at the time of the print.</summary>
    public required string ProjectName { get; init; }

    public PrintJobStatus Status { get; set; } = PrintJobStatus.Printed;

    public required DateTime CreatedAtUtc { get; init; }

    public DateTime? FinishedAtUtc { get; set; }

    public string Note { get; set; } = string.Empty;
}
