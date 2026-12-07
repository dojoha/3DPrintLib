using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace PrintLib.Infrastructure.Identity;

public sealed class JwtOptions
{
    public const string Issuer = "printlib";
    public const string Audience = "printlib";
    public const string StampClaim = "stamp";
    public const int MinimumKeyLength = 32;

    /// <summary>Environment variable JWT_SIGNING_KEY.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    public SymmetricSecurityKey CreateKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}
