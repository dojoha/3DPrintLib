using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PrintLib.Application.Auth;
using PrintLib.Application.Users;
using PrintLib.Domain.Users;

namespace PrintLib.Infrastructure.Identity;

/// <summary>Creates the roles and, if there is no admin yet, the one from ADMIN_EMAIL and ADMIN_PASSWORD.</summary>
public sealed partial class IdentitySeeder(
    RoleManager<IdentityRole<Guid>> roles,
    IUserStore users,
    IConfiguration configuration,
    ILogger<IdentitySeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        foreach (var role in new[] { Roles.Admin, Roles.User })
        {
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.CreateVersion7() });
            }
        }

        if (await users.CountActiveAdminsAsync(cancellationToken) > 0)
        {
            return;
        }

        var email = configuration["ADMIN_EMAIL"];
        var password = configuration["ADMIN_PASSWORD"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            LogNoAdmin(logger);
            return;
        }

        var validation = await new CreateUserValidator()
            .ValidateAsync(new CreateUserRequest(email, password, true), cancellationToken);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException($"ADMIN_EMAIL / ADMIN_PASSWORD: {validation}");
        }

        await users.CreateAsync(email, password, isAdmin: true, cancellationToken);
        LogAdminCreated(logger);
    }

    [LoggerMessage(LogLevel.Warning, "There is no admin account. Set ADMIN_EMAIL and ADMIN_PASSWORD and restart.")]
    private static partial void LogNoAdmin(ILogger logger);

    [LoggerMessage(LogLevel.Information, "Initial admin account created.")]
    private static partial void LogAdminCreated(ILogger logger);
}
