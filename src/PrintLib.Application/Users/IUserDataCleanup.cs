namespace PrintLib.Application.Users;

/// <summary>Removes derived data of a user that the database cannot delete by itself.</summary>
public interface IUserDataCleanup
{
    /// <summary>Called before the account is deleted; returns the action to run afterwards.</summary>
    Task<Action> PrepareAsync(Guid userId, CancellationToken cancellationToken);
}
