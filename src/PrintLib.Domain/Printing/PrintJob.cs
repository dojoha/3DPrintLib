namespace PrintLib.Domain.Printing;

public enum PrintJobStatus
{
    /// <summary>Opened in the slicer.</summary>
    Opened,

    /// <summary>The planned consumption is known; the stock is unchanged.</summary>
    Sliced,

    /// <summary>The printer was seen working on it.</summary>
    Printing,

    /// <summary>The consumption was booked in full.</summary>
    Printed,

    /// <summary>Cancelled or failed; the share up to then was booked.</summary>
    Aborted,

    /// <summary>The user has to say what was used.</summary>
    NeedsReview,

    /// <summary>The booking was undone. The printer does not book it again.</summary>
    Reverted,
}

/// <summary>One print of a project, from opening it in the slicer to the booking of the filament.</summary>
public sealed class PrintJob
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    /// <summary>Null once the file was removed from the library.</summary>
    public Guid? FileId { get; set; }

    public required string ProjectName { get; init; }

    /// <summary>Part of the file name given to the slicer, so that its reports and the printer find the job.</summary>
    public required string Code { get; init; }

    public PrintJobStatus Status { get; set; } = PrintJobStatus.Opened;

    public required DateTime CreatedAtUtc { get; init; }

    public DateTime? SlicedAtUtc { get; set; }

    /// <summary>When the printer was first seen working on the job.</summary>
    public DateTime? StartedAtUtc { get; set; }

    public DateTime? FinishedAtUtc { get; set; }

    /// <summary>Error code of the printer when the print failed; null if none.</summary>
    public int? ErrorCode { get; set; }

    public int? PrintTimeSeconds { get; set; }

    /// <summary>As last reported by the printer.</summary>
    public int ProgressPercent { get; set; }

    public string Warning { get; set; } = string.Empty;

    /// <summary>Entered by hand ("printed it"), not created by the slicer; there is no consumption.</summary>
    public bool Manual { get; init; }

    public string Note { get; set; } = string.Empty;

    /// <summary>Changes with every booking, so that two of them at the same time cannot both succeed.</summary>
    public Guid Version { get; set; } = Guid.NewGuid();

    public List<PrintJobSlot> Slots { get; } = [];

    public bool IsBooked => Status is PrintJobStatus.Printed or PrintJobStatus.Aborted;

    public bool HasPlan => Slots.Any(s => s.PlannedGrams > 0);
}

/// <summary>One filament of the project and the spool it is taken from.</summary>
public sealed class PrintJobSlot
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid JobId { get; init; }

    /// <summary>Counted from 1, like in the slicer.</summary>
    public required int Slot { get; init; }

    public string Material { get; init; } = string.Empty;

    public string ColorHex { get; init; } = string.Empty;

    public Guid? SpoolId { get; set; }

    public decimal? PlannedGrams { get; set; }

    public decimal? PlannedMillimetres { get; set; }

    public decimal BookedGrams { get; set; }
}
