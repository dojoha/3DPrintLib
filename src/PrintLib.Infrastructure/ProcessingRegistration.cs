using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PrintLib.Application.Processing;
using PrintLib.Infrastructure.Persistence;
using PrintLib.Infrastructure.Processing;
using PrintLib.Infrastructure.Rendering;

namespace PrintLib.Infrastructure;

internal static class ProcessingRegistration
{
    public static void AddProcessing(this IServiceCollection services)
    {
        services.AddOptions<ProcessingOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                options.MemoryPercent = Read(config, "WORKER_MEMORY_PERCENT", options.MemoryPercent);
                options.ImportParallelism = Read(config, "IMPORT_PARALLELISM", 0);
                options.ThumbnailParallelism = Read(config, "THUMBNAIL_PARALLELISM", 0);
                options.ThumbnailMaximumMegabytes = Read(config, "THUMBNAIL_MAX_MB", options.ThumbnailMaximumMegabytes);
            })
            .Validate(o => o.MemoryPercent is >= 10 and <= 95, "WORKER_MEMORY_PERCENT must be between 10 and 95.")
            .Validate(o => o.ImportParallelism is >= 0 and <= 64, "IMPORT_PARALLELISM must be between 1 and 64.")
            .Validate(o => o.ThumbnailParallelism is >= 0 and <= 64, "THUMBNAIL_PARALLELISM must be between 1 and 64.")
            .Validate(o => o.ThumbnailMaximumMegabytes is > 0 and <= 1024, "THUMBNAIL_MAX_MB must be between 1 and 1024.")
            .ValidateOnStart();

        services.AddSingleton(p => new MemoryBudget(p.GetRequiredService<IOptions<ProcessingOptions>>().Value.MemoryBudgetBytes));
        services.AddSingleton<IThumbnailRenderer, ThumbnailRenderer>();
        services.AddScoped<IThumbnailBacklog, ThumbnailBacklog>();
        services.AddScoped<ThumbnailJob>();
        services.AddScoped<ActivityService>();
        services.AddHostedService<ThumbnailWorker>();
    }

    private static int Read(IConfiguration config, string key, int fallback) =>
        int.TryParse(config[key], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;
}
