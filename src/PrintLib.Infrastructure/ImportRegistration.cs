using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PrintLib.Application.Import;
using PrintLib.Infrastructure.Files;
using PrintLib.Infrastructure.Import;
using PrintLib.Infrastructure.Persistence;

namespace PrintLib.Infrastructure;

internal static class ImportRegistration
{
    public static void AddImport(this IServiceCollection services)
    {
        services.AddOptions<RescanOptions>()
            .Configure<IConfiguration>((options, config) =>
                options.IntervalMinutes = int.TryParse(config["IMPORT_RESCAN_MINUTES"], out var minutes) ? minutes : options.IntervalMinutes)
            .Validate(o => o.IntervalMinutes is > 0 and <= 10_080, "IMPORT_RESCAN_MINUTES must be between 1 and 10080.")
            .ValidateOnStart();

        services.AddSingleton<ImportJobs>();
        services.AddSingleton<IDirectoryScanner, DirectoryScanner>();
        services.AddSingleton<IValidator<StartImportRequest>, StartImportValidator>();
        services.AddScoped<IImportStore, ImportStore>();
        services.AddScoped<ImportService>();
        services.AddScoped<ImportRunner>();
        services.AddHostedService<ImportWorker>();
        services.AddHostedService<RescanScheduler>();
    }
}
