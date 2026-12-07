using PrintLib.Application.Auth;
using PrintLib.Application.Users;

namespace PrintLib.Api.Controllers;

public sealed record UserDto(Guid Id, string Email, bool IsAdmin, bool IsDisabled)
{
    public static UserDto From(UserAccount user) => new(user.Id, user.Email, user.IsAdmin, user.IsDisabled);
}

public sealed record SessionDto(string AccessToken, DateTime ExpiresAtUtc, UserDto User)
{
    public static SessionDto From(Session session) =>
        new(session.AccessToken.Value, session.AccessToken.ExpiresAtUtc, UserDto.From(session.User));
}

public sealed record AuthConfigDto(bool RegistrationEnabled);
