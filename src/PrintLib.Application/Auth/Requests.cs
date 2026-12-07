using PrintLib.Application.Users;

namespace PrintLib.Application.Auth;

public sealed record RegisterRequest(string Email, string Password);

public sealed record LoginRequest(string Email, string Password);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Email, string Token, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record Session(UserAccount User, AccessToken AccessToken, string RefreshToken, DateTime RefreshExpiresAtUtc);
