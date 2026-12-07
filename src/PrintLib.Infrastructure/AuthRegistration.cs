using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PrintLib.Application.Auth;
using PrintLib.Application.Users;
using PrintLib.Infrastructure.Email;
using PrintLib.Infrastructure.Identity;
using PrintLib.Infrastructure.Persistence;

namespace PrintLib.Infrastructure;

internal static class AuthRegistration
{
    public static void AddAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);

        // Values are read through the provider's configuration, so that test hosts can override them.
        services.AddOptions<AuthOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                options.RegistrationEnabled = bool.TryParse(config["REGISTRATION_ENABLED"], out var enabled) && enabled;
                if (config["PUBLIC_URL"] is { Length: > 0 } url)
                {
                    options.PublicUrl = url;
                }
            })
            .Validate(o => Uri.TryCreate(o.PublicUrl, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https",
                "PUBLIC_URL must be an absolute http(s) URL.")
            .ValidateOnStart();

        services.AddOptions<JwtOptions>()
            .Configure<IConfiguration>((options, config) => options.SigningKey = config["JWT_SIGNING_KEY"] ?? string.Empty)
            .Validate(o => o.SigningKey.Length >= JwtOptions.MinimumKeyLength,
                $"JWT_SIGNING_KEY needs at least {JwtOptions.MinimumKeyLength} characters.")
            .ValidateOnStart();

        services.AddOptions<SmtpOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                options.Host = config["SMTP_HOST"] ?? string.Empty;
                options.Port = int.TryParse(config["SMTP_PORT"], out var port) ? port : options.Port;
                options.User = config["SMTP_USER"] ?? string.Empty;
                options.Password = config["SMTP_PASSWORD"] ?? string.Empty;
                options.From = config["SMTP_FROM"] ?? string.Empty;
            })
            .Validate(o => o.Host.Length == 0 || o.From.Length > 0, "SMTP_FROM is required when SMTP_HOST is set.")
            .ValidateOnStart();

        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                // Length instead of character classes (NIST SP 800-63B).
                options.Password.RequiredLength = PasswordRules.MinimumLength;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        // Reset links must survive a restart of the container.
        var dataProtection = services.AddDataProtection().SetApplicationName("printlib");
        if (configuration["KEYS_PATH"] is { Length: > 0 } keys)
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keys));
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearer>();

        services.AddScoped<IUserStore, UserStore>();
        services.AddScoped<IRefreshTokenStore, RefreshTokenStore>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<IEmailSender>(p => p.GetRequiredService<EmailQueue>());
        services.AddHostedService(p => p.GetRequiredService<EmailQueue>());
        services.AddScoped<IdentitySeeder>();

        services.AddSingleton<IValidator<RegisterRequest>, RegisterValidator>();
        services.AddSingleton<IValidator<ResetPasswordRequest>, ResetPasswordValidator>();
        services.AddSingleton<IValidator<ChangePasswordRequest>, ChangePasswordValidator>();
        services.AddSingleton<IValidator<CreateUserRequest>, CreateUserValidator>();
        services.AddSingleton<IValidator<SetPasswordRequest>, SetPasswordValidator>();
        services.AddScoped<AuthService>();
        services.AddScoped<UserAdminService>();
    }
}
