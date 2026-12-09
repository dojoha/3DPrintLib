using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Users;
using PrintLib.Domain.Users;

namespace PrintLib.Application.Auth;

public sealed class AuthService(
    IUserStore users,
    IRefreshTokenStore refreshTokens,
    IAccessTokenIssuer accessTokens,
    IEmailSender email,
    IOptions<AuthOptions> options,
    TimeProvider time,
    IValidator<RegisterRequest> registerValidator,
    IValidator<ResetPasswordRequest> resetValidator,
    IValidator<ChangePasswordRequest> changeValidator)
{
    private readonly AuthOptions _options = options.Value;

    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public async Task<Session> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        if (!_options.RegistrationEnabled)
        {
            throw new AppException(ErrorKind.Forbidden, "registrationDisabled", "Die Registrierung ist abgeschaltet.");
        }

        await registerValidator.ValidateAndThrowAsync(request, cancellationToken);
        var user = await users.CreateAsync(request.Email, request.Password, isAdmin: false, cancellationToken);
        return await StartSessionAsync(user, Guid.CreateVersion7(), cancellationToken);
    }

    public async Task<Session> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await users.FindByEmailAsync(request.Email ?? string.Empty, cancellationToken);

        // One message for all cases, so that accounts cannot be probed.
        if (user is null
            || !await users.CheckPasswordAsync(user.Id, request.Password ?? string.Empty, cancellationToken)
            || user.IsDisabled)
        {
            throw new AppException(ErrorKind.Unauthorized, "loginFailed", "Anmeldung fehlgeschlagen. Nach mehreren Fehlversuchen ist das Konto kurz gesperrt.");
        }

        return await StartSessionAsync(user, Guid.CreateVersion7(), cancellationToken);
    }

    public async Task<Session> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        var stored = await FindAsync(refreshToken, cancellationToken) ?? throw SessionExpired();
        var now = UtcNow;

        if (stored.RevokedAtUtc is { } revokedAt)
        {
            // A replaced token that shows up late was probably copied: end the whole login.
            if (now - revokedAt > _options.RefreshReuseGrace)
            {
                await refreshTokens.RevokeFamilyAsync(stored.FamilyId, now, cancellationToken);
            }

            throw SessionExpired();
        }

        if (!stored.IsActive(now) || !await refreshTokens.TryRevokeAsync(stored.Id, now, cancellationToken))
        {
            throw SessionExpired();
        }

        var user = await users.FindByIdAsync(stored.UserId, cancellationToken);
        if (user is null || user.IsDisabled)
        {
            throw SessionExpired();
        }

        return await StartSessionAsync(user, stored.FamilyId, cancellationToken);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (await FindAsync(refreshToken, cancellationToken) is { } stored)
        {
            await refreshTokens.RevokeFamilyAsync(stored.FamilyId, UtcNow, cancellationToken);
        }
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await users.FindByEmailAsync(request.Email ?? string.Empty, cancellationToken);
        if (user is null || user.IsDisabled)
        {
            return;
        }

        var token = await users.CreatePasswordResetTokenAsync(user.Id, cancellationToken);

        // The fragment is not sent to servers and therefore does not end up in access logs.
        var link = $"{_options.PublicUrl.TrimEnd('/')}/passwort-zuruecksetzen#email={Uri.EscapeDataString(user.Email)}&token={Uri.EscapeDataString(token)}";
        // The language of the request decides; German is the default.
        var message = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en"
            ? new EmailMessage(user.Email, "Reset password", $"Use this link to set a new password:\n\n{link}\n\nIf you did not request this, ignore this message.")
            : new EmailMessage(user.Email, "Passwort zurücksetzen", $"Über diesen Link vergibst du ein neues Passwort:\n\n{link}\n\nFalls du das nicht angefordert hast, ignoriere diese Nachricht.");
        await email.SendAsync(message, cancellationToken);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await resetValidator.ValidateAndThrowAsync(request, cancellationToken);
        var user = await users.FindByEmailAsync(request.Email, cancellationToken);
        if (user is null || !await users.ResetPasswordAsync(user.Id, request.Token, request.Password, cancellationToken))
        {
            throw new AppException(ErrorKind.Invalid, "linkInvalid", "Der Link ist ungültig oder abgelaufen.");
        }

        await refreshTokens.RevokeAllAsync(user.Id, UtcNow, cancellationToken);
    }

    /// <summary>Changes the password, ends all other logins and returns a new session.</summary>
    public async Task<Session> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await changeValidator.ValidateAndThrowAsync(request, cancellationToken);
        await users.ChangePasswordAsync(userId, request.CurrentPassword, request.NewPassword, cancellationToken);
        await refreshTokens.RevokeAllAsync(userId, UtcNow, cancellationToken);
        var user = await users.FindByIdAsync(userId, cancellationToken) ?? throw SessionExpired();
        return await StartSessionAsync(user, Guid.CreateVersion7(), cancellationToken);
    }

    private static AppException SessionExpired() => new(ErrorKind.Unauthorized, "sessionExpired", "Die Sitzung ist abgelaufen.");

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private async Task<RefreshToken?> FindAsync(string? token, CancellationToken cancellationToken) =>
        string.IsNullOrEmpty(token) ? null : await refreshTokens.FindByHashAsync(Hash(token), cancellationToken);

    private async Task<Session> StartSessionAsync(UserAccount user, Guid familyId, CancellationToken cancellationToken)
    {
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var now = UtcNow;
        var token = new RefreshToken
        {
            UserId = user.Id,
            FamilyId = familyId,
            TokenHash = Hash(secret),
            CreatedAtUtc = now,
            ExpiresAtUtc = now + _options.RefreshTokenLifetime,
        };
        await refreshTokens.AddAsync(token, cancellationToken);
        return new Session(user, accessTokens.Issue(user), secret, token.ExpiresAtUtc);
    }
}
