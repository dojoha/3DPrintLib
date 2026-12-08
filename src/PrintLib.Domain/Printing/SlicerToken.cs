namespace PrintLib.Domain.Printing;

/// <summary>Lets the helper on the PC of a user report consumption. Only the hash is stored.</summary>
public sealed class SlicerToken
{
    public required Guid UserId { get; init; }

    public required string TokenHash { get; set; }

    public required DateTime CreatedAtUtc { get; set; }
}
