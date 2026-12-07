namespace PrintLib.Application.Auth;

public sealed class AuthOptions
{
    /// <summary>Environment variable REGISTRATION_ENABLED.</summary>
    public bool RegistrationEnabled { get; set; }

    /// <summary>Environment variable PUBLIC_URL. Base of links in e-mails; never taken from the request.</summary>
    public string PublicUrl { get; set; } = "http://localhost:8080";

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(14);

    /// <summary>Within this time a replaced token is treated as a parallel request, not as theft.</summary>
    public TimeSpan RefreshReuseGrace { get; set; } = TimeSpan.FromSeconds(10);
}
