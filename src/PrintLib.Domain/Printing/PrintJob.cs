namespace PrintLib.Domain.Printing;

public enum PrintJobStatus
{
    /// <summary>The print worked.</summary>
    Printed,

    /// <summary>The print failed or was cancelled.</summary>
    Aborted,
}

public enum PrintJobSource
{
    /// <summary>The user entered it.</summary>
    Manual,

    /// <summary>The printer reported it.</summary>
    Printer,
}

/// <summary>One print of a model, as the history of the model lists it.</summary>
public sealed class PrintJob
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    /// <summary>Null once the file was removed from the library, or while the print is not assigned to a model.</summary>
    public Guid? FileId { get; set; }

    /// <summary>The name of the file at the time of the print.</summary>
    public required string ProjectName { get; init; }

    public PrintJobStatus Status { get; set; } = PrintJobStatus.Printed;

    public PrintJobSource Source { get; init; } = PrintJobSource.Manual;

    public required DateTime CreatedAtUtc { get; init; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? FinishedAtUtc { get; set; }

    /// <summary>Seconds of one print, measured by the printer or planned by the slicer.</summary>
    public int? PrintTimeSeconds { get; set; }

    /// <summary>How many pieces were printed; the usage lines hold the consumption of one piece.</summary>
    public int Copies { get; set; } = 1;

    /// <summary>Surcharge for purge and waste.</summary>
    public decimal WastePercent { get; set; }

    public string Note { get; set; } = string.Empty;

    /// <summary>Identifies a print reported by the printer, so that it is entered once.</summary>
    public string? ExternalKey { get; init; }

    public List<PrintUsage> Usage { get; } = [];

    /// <summary>Grams of one line for all copies, with the surcharge and the extra grams.</summary>
    public decimal TotalGrams(PrintUsage line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return Math.Round((line.PerCopyGrams * Copies * (1 + WastePercent / 100)) + line.ExtraGrams, 2, MidpointRounding.AwayFromZero);
    }
}

/// <summary>The consumption of one filament in a print.</summary>
public sealed class PrintUsage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid JobId { get; init; }

    public required int Slot { get; set; }

    public string Material { get; set; } = string.Empty;

    /// <summary>"#rrggbb" or empty.</summary>
    public string ColorHex { get; set; } = string.Empty;

    /// <summary>The spool the material came from; null if none was chosen, then nothing is booked.</summary>
    public Guid? SpoolId { get; set; }

    public decimal PerCopyMillimetres { get; set; }

    public decimal PerCopyGrams { get; set; }

    /// <summary>Waste in grams by hand, on top of the surcharge.</summary>
    public decimal ExtraGrams { get; set; }

    /// <summary>Cost of one piece according to the slicer; used if the spool has no price.</summary>
    public decimal? PerCopyCost { get; set; }

    /// <summary>The slicer and the count of the extrusion differ noticeably.</summary>
    public bool Deviates { get; set; }

    /// <summary>What was taken from the spool; it is given back in the same amount.</summary>
    public decimal BookedGrams { get; set; }

    /// <summary>Cost at the time of booking.</summary>
    public decimal? Cost { get; set; }
}
