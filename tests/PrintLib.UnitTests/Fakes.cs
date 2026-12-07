using Microsoft.Extensions.Options;
using PrintLib.Application.Auth;
using PrintLib.Application.Common;
using PrintLib.Application.Users;
using PrintLib.Domain.Users;

namespace PrintLib.UnitTests;

internal sealed class ManualTime : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class FakeUserStore : IUserStore
{
    private readonly Dictionary<Guid, (UserAccount Account, string Password)> _users = [];

    public UserAccount Add(string email, bool isAdmin = false, string password = "correct-password")
    {
        var account = new UserAccount(Guid.NewGuid(), email, isAdmin, false, "stamp");
        _users[account.Id] = (account, password);
        return account;
    }

    public Task<UserAccount?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_users.TryGetValue(id, out var user) ? user.Account : null);

    public Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult(_users.Values.Select(u => u.Account).SingleOrDefault(a => a.Email == email));

    public Task<IReadOnlyList<UserAccount>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UserAccount>>([.. _users.Values.Select(u => u.Account)]);

    public Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_users.Values.Count(u => u.Account is { IsAdmin: true, IsDisabled: false }));

    public Task<UserAccount> CreateAsync(string email, string password, bool isAdmin, CancellationToken cancellationToken) =>
        Task.FromResult(Add(email, isAdmin, password));

    public Task<bool> CheckPasswordAsync(Guid id, string password, CancellationToken cancellationToken) =>
        Task.FromResult(_users[id].Password == password);

    public Task ChangePasswordAsync(Guid id, string currentPassword, string newPassword, CancellationToken cancellationToken) =>
        SetPasswordAsync(id, newPassword, cancellationToken);

    public Task SetPasswordAsync(Guid id, string newPassword, CancellationToken cancellationToken)
    {
        _users[id] = (_users[id].Account, newPassword);
        return Task.CompletedTask;
    }

    public Task<string> CreatePasswordResetTokenAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult("reset+token");

    public Task<bool> ResetPasswordAsync(Guid id, string token, string newPassword, CancellationToken cancellationToken) =>
        Task.FromResult(token == "reset+token");

    public Task UpdateAsync(Guid id, bool isAdmin, bool isDisabled, CancellationToken cancellationToken)
    {
        var (account, password) = _users[id];
        _users[id] = (account with { IsAdmin = isAdmin, IsDisabled = isDisabled }, password);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _users.Remove(id);
        return Task.CompletedTask;
    }
}

internal sealed class FakeRefreshTokenStore : IRefreshTokenStore
{
    public List<RefreshToken> Tokens { get; } = [];

    public Task AddAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        Tokens.Add(token);
        return Task.CompletedTask;
    }

    public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        Task.FromResult(Tokens.SingleOrDefault(t => t.TokenHash == tokenHash));

    public Task<bool> TryRevokeAsync(Guid id, DateTime utcNow, CancellationToken cancellationToken) =>
        Task.FromResult(Revoke(t => t.Id == id, utcNow) == 1);

    public Task RevokeFamilyAsync(Guid familyId, DateTime utcNow, CancellationToken cancellationToken) =>
        Task.FromResult(Revoke(t => t.FamilyId == familyId, utcNow));

    public Task RevokeAllAsync(Guid userId, DateTime utcNow, CancellationToken cancellationToken) =>
        Task.FromResult(Revoke(t => t.UserId == userId, utcNow));

    private int Revoke(Func<RefreshToken, bool> match, DateTime utcNow)
    {
        var hits = Tokens.Where(t => t.RevokedAtUtc is null && match(t)).ToList();
        hits.ForEach(t => t.RevokedAtUtc = utcNow);
        return hits.Count;
    }
}

internal sealed class AuthFixture : IAccessTokenIssuer, IEmailSender, ICurrentUser
{
    public FakeUserStore Users { get; } = new();

    public FakeRefreshTokenStore Tokens { get; } = new();

    public ManualTime Time { get; } = new();

    public List<EmailMessage> Mails { get; } = [];

    public AuthOptions Options { get; } = new() { PublicUrl = "https://prints.example/" };

    public Guid Id { get; set; }

    public AuthService Auth => new(
        Users, Tokens, this, this, Microsoft.Extensions.Options.Options.Create(Options), Time,
        new RegisterValidator(), new ResetPasswordValidator(), new ChangePasswordValidator());

    public UserAdminService Admin => new(Users, Tokens, this, Time, [], new CreateUserValidator(), new SetPasswordValidator());

    public AccessToken Issue(UserAccount user) => new("access", Time.Now.UtcDateTime.AddMinutes(15));

    public ValueTask SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        Mails.Add(message);
        return ValueTask.CompletedTask;
    }
}
