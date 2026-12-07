using PrintLib.Application.Users;
using PrintLib.Domain.Users;

namespace PrintLib.Application.Auth;

public interface IRefreshTokenStore
{
    Task AddAsync(RefreshToken token, CancellationToken cancellationToken);

    Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Revokes the token only if it is not revoked yet. Returns false if another request was faster.</summary>
    Task<bool> TryRevokeAsync(Guid id, DateTime utcNow, CancellationToken cancellationToken);

    Task RevokeFamilyAsync(Guid familyId, DateTime utcNow, CancellationToken cancellationToken);

    Task RevokeAllAsync(Guid userId, DateTime utcNow, CancellationToken cancellationToken);
}

public sealed record AccessToken(string Value, DateTime ExpiresAtUtc);

public interface IAccessTokenIssuer
{
    AccessToken Issue(UserAccount user);
}

public sealed record EmailMessage(string To, string Subject, string Body);

public interface IEmailSender
{
    /// <summary>Queues the message and returns without waiting for delivery.</summary>
    ValueTask SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
