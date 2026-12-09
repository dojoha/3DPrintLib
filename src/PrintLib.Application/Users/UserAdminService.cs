using FluentValidation;
using PrintLib.Application.Auth;
using PrintLib.Application.Common;

namespace PrintLib.Application.Users;

public sealed record CreateUserRequest(string Email, string Password, bool IsAdmin);

public sealed record UpdateUserRequest(bool IsAdmin, bool IsDisabled);

public sealed record SetPasswordRequest(string Password);

public sealed class UserAdminService(
    IUserStore users,
    IRefreshTokenStore refreshTokens,
    ICurrentUser currentUser,
    TimeProvider time,
    IEnumerable<IUserDataCleanup> cleanups,
    IValidator<CreateUserRequest> createValidator,
    IValidator<SetPasswordRequest> passwordValidator)
{
    public Task<IReadOnlyList<UserAccount>> ListAsync(CancellationToken cancellationToken) =>
        users.ListAsync(cancellationToken);

    public async Task<UserAccount> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);
        return await users.CreateAsync(request.Email, request.Password, request.IsAdmin, cancellationToken);
    }

    public async Task UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await GetAsync(id, cancellationToken);
        if (id == currentUser.Id && (!request.IsAdmin || request.IsDisabled))
        {
            throw new AppException(ErrorKind.Conflict, "selfLockout", "Du kannst dir nicht selbst die Admin-Rechte entziehen oder dich sperren.");
        }

        await EnsureAdminRemainsAsync(user, request.IsAdmin && !request.IsDisabled, cancellationToken);
        await users.UpdateAsync(id, request.IsAdmin, request.IsDisabled, cancellationToken);
        await refreshTokens.RevokeAllAsync(id, time.GetUtcNow().UtcDateTime, cancellationToken);
    }

    public async Task SetPasswordAsync(Guid id, SetPasswordRequest request, CancellationToken cancellationToken)
    {
        await passwordValidator.ValidateAndThrowAsync(request, cancellationToken);
        await GetAsync(id, cancellationToken);
        await users.SetPasswordAsync(id, request.Password, cancellationToken);
        await refreshTokens.RevokeAllAsync(id, time.GetUtcNow().UtcDateTime, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await GetAsync(id, cancellationToken);
        if (id == currentUser.Id)
        {
            throw new AppException(ErrorKind.Conflict, "selfDelete", "Du kannst dein eigenes Konto nicht löschen.");
        }

        await EnsureAdminRemainsAsync(user, staysActiveAdmin: false, cancellationToken);
        var afterwards = new List<Action>();
        foreach (var cleanup in cleanups)
        {
            afterwards.Add(await cleanup.PrepareAsync(id, cancellationToken));
        }

        await users.DeleteAsync(id, cancellationToken);
        afterwards.ForEach(action => action());
    }

    private async Task<UserAccount> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await users.FindByIdAsync(id, cancellationToken)
        ?? throw new AppException(ErrorKind.NotFound, "userNotFound", "Benutzer nicht gefunden.");

    private async Task EnsureAdminRemainsAsync(UserAccount user, bool staysActiveAdmin, CancellationToken cancellationToken)
    {
        if (user is { IsAdmin: true, IsDisabled: false }
            && !staysActiveAdmin
            && await users.CountActiveAdminsAsync(cancellationToken) <= 1)
        {
            throw new AppException(ErrorKind.Conflict, "lastAdmin", "Mindestens ein aktiver Admin muss bleiben.");
        }
    }
}
