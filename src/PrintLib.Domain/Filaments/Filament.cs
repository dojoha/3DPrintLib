namespace PrintLib.Domain.Filaments;

public enum PriceUnit
{
    Spool,
    Gram,
    HundredGrams,
    Kilogram,
}

/// <summary>A kind of filament: material and colour. The physical rolls are its spools.</summary>
public sealed class Filament
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid OwnerId { get; init; }

    public required string Material { get; set; }

    public required string ColorName { get; set; }

    /// <summary>"#rrggbb".</summary>
    public required string ColorHex { get; set; }

    /// <summary>Overrides the threshold of the user.</summary>
    public int? LowStockGrams { get; set; }

    public string Notes { get; set; } = string.Empty;

    public List<Spool> Spools { get; } = [];

    public decimal RemainingGrams => Spools.Sum(s => s.RemainingGrams);

    public bool IsLow(int defaultThreshold) => RemainingGrams < (LowStockGrams ?? defaultThreshold);
}

public sealed class Spool
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid FilamentId { get; init; }

    public string Manufacturer { get; set; } = string.Empty;

    /// <summary>The product line, for example "Matt" or "PLA+".</summary>
    public string ProductType { get; set; } = string.Empty;

    public required decimal DiameterMm { get; set; }

    public int? NozzleTemperature { get; set; }

    public int? BedTemperature { get; set; }

    /// <summary>Filament of the full spool, without the spool itself.</summary>
    public required decimal WeightGrams { get; set; }

    /// <summary>Changes only through <see cref="SetRemaining"/>, so that every change is recorded.</summary>
    public decimal RemainingGrams { get; private set; }

    public decimal? PriceAmount { get; set; }

    public PriceUnit PriceUnit { get; set; }

    public DateOnly? PurchasedOn { get; set; }

    public string Location { get; set; } = string.Empty;

    public string Comment { get; set; } = string.Empty;

    public string? PhotoVersion { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public decimal? PricePerKilogram => PriceAmount is not { } amount
        ? null
        : PriceUnit switch
        {
            PriceUnit.Gram => amount * 1000,
            PriceUnit.HundredGrams => amount * 10,
            PriceUnit.Kilogram => amount,
            _ => WeightGrams > 0 ? amount * 1000 / WeightGrams : null,
        };

    public SpoolBooking SetRemaining(decimal grams, string reason, DateTime nowUtc, Guid? jobId = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(grams);
        var booking = new SpoolBooking
        {
            SpoolId = Id,
            JobId = jobId,
            ChangeGrams = grams - RemainingGrams,
            RemainingGrams = grams,
            Reason = reason,
            CreatedAtUtc = nowUtc,
        };
        RemainingGrams = grams;
        return booking;
    }
}

/// <summary>One change of the remaining weight.</summary>
public sealed class SpoolBooking
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid SpoolId { get; init; }

    /// <summary>The print job that caused the change, if any.</summary>
    public Guid? JobId { get; init; }

    public required decimal ChangeGrams { get; init; }

    public required decimal RemainingGrams { get; init; }

    public required string Reason { get; init; }

    public required DateTime CreatedAtUtc { get; init; }
}

/// <summary>Kept in the database, so that a database backup contains the photos.</summary>
public sealed class SpoolPhoto
{
    public required Guid SpoolId { get; init; }

    public required byte[] Jpeg { get; set; }
}

public sealed class FilamentSettings
{
    public const int DefaultLowStockGrams = 200;

    public required Guid UserId { get; init; }

    public int LowStockGrams { get; set; } = DefaultLowStockGrams;
}
