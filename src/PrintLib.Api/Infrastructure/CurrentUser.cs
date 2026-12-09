using Microsoft.IdentityModel.JsonWebTokens;
using PrintLib.Application.Common;

namespace PrintLib.Api.Infrastructure;

internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid Id =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id)
            ? id
            : throw new AppException(ErrorKind.Unauthorized, "notSignedIn", "Nicht angemeldet.");
}
