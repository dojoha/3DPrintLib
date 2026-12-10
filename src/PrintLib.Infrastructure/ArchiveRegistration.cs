using Microsoft.Extensions.DependencyInjection;
using PrintLib.Application.Archives;
using PrintLib.Application.Common;
using PrintLib.Infrastructure.Archives;

namespace PrintLib.Infrastructure;

internal static class ArchiveRegistration
{
    public static void AddArchives(this IServiceCollection services)
    {
        services.AddScoped<UserContext>();
        services.AddSingleton<ArchiveJobs>();
        services.AddSingleton<IArchiveReader, SharpCompressReader>();
        services.AddScoped<ArchiveService>();
        services.AddScoped<ArchiveRunner>();
        services.AddHostedService<ArchiveWorker>();
    }
}
