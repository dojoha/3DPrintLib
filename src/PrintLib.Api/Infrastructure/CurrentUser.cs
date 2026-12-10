using Microsoft.IdentityModel.JsonWebTokens;
using PrintLib.Application.Common;

namespace PrintLib.Api.Infrastructure;

/// <summary>The signed-in user of the request, or the owner of the job that a worker runs.</summary>
internal sealed class CurrentUser(IHttpContextAccessor accessor, UserContext background) : ICurrentUser
{
    public Guid Id =>
        background.Id ?? (Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id)
            ? id
            : throw new AppException(ErrorKind.Unauthorized, "notSignedIn", "Nicht angemeldet."));
}
