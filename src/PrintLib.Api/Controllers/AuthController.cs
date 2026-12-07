using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using PrintLib.Application.Auth;
using PrintLib.Application.Common;

namespace PrintLib.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth, ICurrentUser currentUser, IOptions<AuthOptions> options) : ControllerBase
{
    public const string RateLimitPolicy = "auth";
    private const string RefreshCookie = "printlib_refresh";

    [HttpGet("config")]
    [AllowAnonymous]
    public AuthConfigDto Config() => new(options.Value.RegistrationEnabled);

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<SessionDto> Register(RegisterRequest request, CancellationToken cancellationToken) =>
        SignedIn(await auth.RegisterAsync(request, cancellationToken));

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<SessionDto> Login(LoginRequest request, CancellationToken cancellationToken) =>
        SignedIn(await auth.LoginAsync(request, cancellationToken));

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<SessionDto> Refresh(CancellationToken cancellationToken) =>
        SignedIn(await auth.RefreshAsync(Request.Cookies[RefreshCookie], cancellationToken));

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await auth.LogoutAsync(Request.Cookies[RefreshCookie], cancellationToken);
        Response.Cookies.Delete(RefreshCookie, RefreshCookieOptions(null));
        return NoContent();
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await auth.ForgotPasswordAsync(request, cancellationToken);
        return Accepted();
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await auth.ResetPasswordAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPost("change-password")]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<SessionDto> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        SignedIn(await auth.ChangePasswordAsync(currentUser.Id, request, cancellationToken));

    private SessionDto SignedIn(Session session)
    {
        Response.Cookies.Append(RefreshCookie, session.RefreshToken, RefreshCookieOptions(session.RefreshExpiresAtUtc));
        return SessionDto.From(session);
    }

    // Secure follows the request, so that sign-in also works over plain HTTP in a local network.
    private CookieOptions RefreshCookieOptions(DateTime? expiresUtc) => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        Expires = expiresUtc is { } value ? new DateTimeOffset(value, TimeSpan.Zero) : null,
    };
}
