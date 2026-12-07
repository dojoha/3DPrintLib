using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using PrintLib.Application.Users;

namespace PrintLib.Infrastructure.Identity;

internal sealed class ConfigureJwtBearer(IOptions<JwtOptions> jwt) : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(string? name, JwtBearerOptions options) => Configure(options);

    public void Configure(JwtBearerOptions options)
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters.ValidIssuer = JwtOptions.Issuer;
        options.TokenValidationParameters.ValidAudience = JwtOptions.Audience;
        options.TokenValidationParameters.IssuerSigningKey = jwt.Value.CreateKey();
        options.TokenValidationParameters.RoleClaimType = "role";
        options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
        options.Events = new JwtBearerEvents
        {
            // Locking, deleting or changing an account takes effect at once, not when the token expires.
            OnTokenValidated = async context =>
            {
                var users = context.HttpContext.RequestServices.GetRequiredService<IUserStore>();
                var subject = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                var user = Guid.TryParse(subject, out var id)
                    ? await users.FindByIdAsync(id, context.HttpContext.RequestAborted)
                    : null;
                if (user is null || user.IsDisabled
                    || user.SecurityStamp != context.Principal?.FindFirst(JwtOptions.StampClaim)?.Value)
                {
                    context.Fail("The token is no longer valid.");
                }
            },
        };
    }
}
