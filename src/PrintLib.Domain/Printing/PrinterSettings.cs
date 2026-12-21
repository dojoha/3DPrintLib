namespace PrintLib.Domain.Printing;

/// <summary>The printer that is watched; one row for the whole installation. The access code is stored protected.</summary>
public sealed class PrinterSettings
{
    public static readonly Guid SingleId = new("00000000-0000-0000-0000-000000000001");

    public Guid Id { get; init; } = SingleId;

    public string Host { get; set; } = string.Empty;

    public string Serial { get; set; } = string.Empty;

    /// <summary>Encrypted with the data protection keys of the application.</summary>
    public string ProtectedAccessCode { get; set; } = string.Empty;

    /// <summary>The account the prints go to; empty = the first administrator.</summary>
    public string OwnerEmail { get; set; } = string.Empty;

    public DateTime UpdatedAtUtc { get; set; }
}
