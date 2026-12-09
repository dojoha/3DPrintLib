using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PrintLib.Application.Library;
using PrintLib.Application.Users;
using PrintLib.Infrastructure.Files;
using PrintLib.Infrastructure.Parsers;
using PrintLib.Infrastructure.Persistence;

namespace PrintLib.Infrastructure;

internal static class LibraryRegistration
{
    public static void AddLibrary(this IServiceCollection services)
    {
        services.AddOptions<LibraryOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                options.MaximumUploadMegabytes = int.TryParse(config["MAX_UPLOAD_MB"], out var upload) ? upload : options.MaximumUploadMegabytes;
                options.PreviewWarningMegabytes = int.TryParse(config["PREVIEW_WARN_MB"], out var preview) ? preview : options.PreviewWarningMegabytes;
            })
            .Validate(o => o.MaximumUploadMegabytes is > 0 and <= 4096, "MAX_UPLOAD_MB must be between 1 and 4096.")
            .Validate(o => o.PreviewWarningMegabytes > 0, "PREVIEW_WARN_MB must be positive.")
            .ValidateOnStart();

        services.AddSingleton<IModelFileParser, StlParser>();
        services.AddSingleton<IModelFileParser, ThreeMfParser>();
        services.AddSingleton<IFileStorage, FileStorage>();
        services.AddSingleton<IThumbnailStore, ThumbnailStore>();
        services.AddScoped<ILibraryRepository, LibraryRepository>();
        services.AddSingleton<IValidator<UpdateFileRequest>, UpdateFileValidator>();
        services.AddSingleton<IValidator<CategoryRequest>, CategoryValidator>();
        services.AddScoped<LibraryService>();
        services.AddScoped<IUserDataCleanup, ThumbnailCleanup>();
        services.AddImport();
        services.AddProcessing();
        services.AddPrinting();
        services.AddProjects();
        services.AddMemoryCache();
        services.AddFilaments();
    }
}
