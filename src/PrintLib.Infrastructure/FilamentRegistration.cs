using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using PrintLib.Application.Filaments;
using PrintLib.Infrastructure.Persistence;

namespace PrintLib.Infrastructure;

internal static class FilamentRegistration
{
    public static void AddFilaments(this IServiceCollection services)
    {
        services.AddSingleton<IValidator<FilamentData>, FilamentDataValidator>();
        services.AddSingleton<IValidator<SpoolData>, SpoolDataValidator>();
        services.AddSingleton<IValidator<AddSpoolsRequest>, AddSpoolsValidator>();
        services.AddSingleton<IValidator<CorrectionRequest>, CorrectionValidator>();
        services.AddScoped<IFilamentRepository, FilamentRepository>();
        services.AddScoped<FilamentService>();
    }
}
