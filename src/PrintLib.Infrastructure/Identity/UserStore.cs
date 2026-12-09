using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Common;
using PrintLib.Application.Users;
using PrintLib.Domain.Users;
using PrintLib.Infrastructure.Persistence;

namespace PrintLib.Infrastructure.Identity;

// UserManager has no CancellationToken parameters; the token is passed to the direct queries.
internal sealed class UserStore(UserManager<AppUser> manager, AppDbContext db) : IUserStore
{
    public async Task<UserAccount?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
        await ToAccountAsync(await db.Users.SingleOrDefaultAsync(u => u.Id == id, cancellationToken));

    public async Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
        await ToAccountAsync(await manager.FindByEmailAsync(email));

    public async Task<IReadOnlyList<UserAccount>> ListAsync(CancellationToken cancellationToken)
    {
        var admins = (await manager.GetUsersInRoleAsync(Roles.Admin)).Select(u => u.Id).ToHashSet();
        var users = await db.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync(cancellationToken);
        return [.. users.Select(u => ToAccount(u, admins.Contains(u.Id)))];
    }

    public async Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken) =>
        (await manager.GetUsersInRoleAsync(Roles.Admin)).Count(u => !u.IsDisabled);

    public async Task<UserAccount> CreateAsync(string email, string password, bool isAdmin, CancellationToken cancellationToken)
    {
        if (await manager.FindByEmailAsync(email) is not null)
        {
            throw new AppException(ErrorKind.Conflict, "emailTaken", "Für diese E-Mail-Adresse gibt es schon ein Konto.");
        }

        var user = new AppUser { Id = Guid.CreateVersion7(), UserName = email, Email = email, LockoutEnabled = true };
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        Ensure(await manager.CreateAsync(user, password));
        Ensure(await manager.AddToRoleAsync(user, isAdmin ? Roles.Admin : Roles.User));
        await transaction.CommitAsync(cancellationToken);
        return ToAccount(user, isAdmin);
    }

    public async Task<bool> CheckPasswordAsync(Guid id, string password, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        if (await manager.IsLockedOutAsync(user))
        {
            return false;
        }

        if (await manager.CheckPasswordAsync(user, password))
        {
            Ensure(await manager.ResetAccessFailedCountAsync(user));
            return true;
        }

        Ensure(await manager.AccessFailedAsync(user));
        return false;
    }

    public async Task ChangePasswordAsync(Guid id, string currentPassword, string newPassword, CancellationToken cancellationToken) =>
        Ensure(await manager.ChangePasswordAsync(await GetAsync(id), currentPassword, newPassword));

    public async Task SetPasswordAsync(Guid id, string newPassword, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        var token = await manager.GeneratePasswordResetTokenAsync(user);
        Ensure(await manager.ResetPasswordAsync(user, token, newPassword));
        Ensure(await manager.SetLockoutEndDateAsync(user, null));
    }

    public async Task<string> CreatePasswordResetTokenAsync(Guid id, CancellationToken cancellationToken) =>
        await manager.GeneratePasswordResetTokenAsync(await GetAsync(id));

    public async Task<bool> ResetPasswordAsync(Guid id, string token, string newPassword, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        var result = await manager.ResetPasswordAsync(user, token, newPassword);
        if (result.Succeeded)
        {
            Ensure(await manager.SetLockoutEndDateAsync(user, null));
        }

        return result.Succeeded;
    }

    public async Task UpdateAsync(Guid id, bool isAdmin, bool isDisabled, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (add, remove) = isAdmin ? (Roles.Admin, Roles.User) : (Roles.User, Roles.Admin);
        if (await manager.IsInRoleAsync(user, remove))
        {
            Ensure(await manager.RemoveFromRoleAsync(user, remove));
        }

        if (!await manager.IsInRoleAsync(user, add))
        {
            Ensure(await manager.AddToRoleAsync(user, add));
        }

        user.IsDisabled = isDisabled;
        Ensure(await manager.UpdateSecurityStampAsync(user));
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        Ensure(await manager.DeleteAsync(await GetAsync(id)));

    private static UserAccount ToAccount(AppUser user, bool isAdmin) =>
        new(user.Id, user.Email!, isAdmin, user.IsDisabled, user.SecurityStamp!);

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            var wrongPassword = result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch));
            throw new AppException(
                ErrorKind.Invalid,
                wrongPassword ? "wrongPassword" : "identityFailed",
                wrongPassword ? "Das aktuelle Passwort ist falsch." : string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }

    private async Task<UserAccount?> ToAccountAsync(AppUser? user) =>
        user is null ? null : ToAccount(user, await manager.IsInRoleAsync(user, Roles.Admin));

    private async Task<AppUser> GetAsync(Guid id) =>
        await manager.FindByIdAsync(id.ToString()) ?? throw new AppException(ErrorKind.NotFound, "userNotFound", "Benutzer nicht gefunden.");
}
