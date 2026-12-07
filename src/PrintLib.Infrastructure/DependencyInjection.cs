using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PrintLib.Application.Storage;
using PrintLib.Infrastructure.Persistence;

namespace PrintLib.Infrastructure;

public static class DependencyInjection
{
    public const string ReadinessTag = "ready";

    // Pinned instead of auto-detected, so that startup does not need a running database.
    internal static readonly MariaDbServerVersion ServerVersion = new(new Version(12, 3, 0));

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>()
            .Configure(options =>
            {
                options.LibraryPath = configuration["LIBRARY_PATH"] ?? string.Empty;
                options.ThumbnailPath = configuration["THUMBNAIL_PATH"] ?? string.Empty;
                options.ImportRoots = configuration["IMPORT_ROOTS"] ?? string.Empty;
            })
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<StorageOptions>, StorageOptionsValidator>();
        services.AddSingleton(provider => StorageLayout.Parse(provider.GetRequiredService<IOptions<StorageOptions>>().Value));

        services.AddOptions<DatabaseOptions>().Bind(configuration.GetSection(DatabaseOptions.SectionName));

        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
            }

            options.UseMySql(connectionString, ServerVersion);
        });

        services.AddAuth(configuration);
        services.AddLibrary();

        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: [ReadinessTag]);

        return services;
    }
}
