using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Auth;
using PrintLib.Domain.Users;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class RefreshTokenStore(AppDbContext db) : IRefreshTokenStore
{
    public async Task AddAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        // Expired tokens of this user are of no use any more.
        await db.RefreshTokens
            .Where(t => t.UserId == token.UserId && t.ExpiresAtUtc < token.CreatedAtUtc)
            .ExecuteDeleteAsync(cancellationToken);
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public async Task<bool> TryRevokeAsync(Guid id, DateTime utcNow, CancellationToken cancellationToken) =>
        await RevokeAsync(db.RefreshTokens.Where(t => t.Id == id), utcNow, cancellationToken) == 1;

    public Task RevokeFamilyAsync(Guid familyId, DateTime utcNow, CancellationToken cancellationToken) =>
        RevokeAsync(db.RefreshTokens.Where(t => t.FamilyId == familyId), utcNow, cancellationToken);

    public Task RevokeAllAsync(Guid userId, DateTime utcNow, CancellationToken cancellationToken) =>
        RevokeAsync(db.RefreshTokens.Where(t => t.UserId == userId), utcNow, cancellationToken);

    private static Task<int> RevokeAsync(IQueryable<RefreshToken> tokens, DateTime utcNow, CancellationToken cancellationToken) =>
        tokens.Where(t => t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAtUtc, utcNow), cancellationToken);
}
