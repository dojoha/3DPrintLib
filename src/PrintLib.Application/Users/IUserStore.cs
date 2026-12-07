namespace PrintLib.Application.Users;

/// <summary>Persistence and password handling of accounts. Changes to credentials or rights renew the security stamp.</summary>
public interface IUserStore
{
    Task<UserAccount?> FindByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserAccount>> ListAsync(CancellationToken cancellationToken);

    Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken);

    Task<UserAccount> CreateAsync(string email, string password, bool isAdmin, CancellationToken cancellationToken);

    /// <summary>Checks the password and counts failures for the temporary lockout.</summary>
    Task<bool> CheckPasswordAsync(Guid id, string password, CancellationToken cancellationToken);

    Task ChangePasswordAsync(Guid id, string currentPassword, string newPassword, CancellationToken cancellationToken);

    Task SetPasswordAsync(Guid id, string newPassword, CancellationToken cancellationToken);

    Task<string> CreatePasswordResetTokenAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ResetPasswordAsync(Guid id, string token, string newPassword, CancellationToken cancellationToken);

    Task UpdateAsync(Guid id, bool isAdmin, bool isDisabled, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
