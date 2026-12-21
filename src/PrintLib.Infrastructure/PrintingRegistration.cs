using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PrintLib.Application.Printing;
using PrintLib.Infrastructure.Persistence;
using PrintLib.Infrastructure.Printer;

namespace PrintLib.Infrastructure;

internal static class PrintingRegistration
{
    public static void AddPrinting(this IServiceCollection services)
    {
        services.AddOptions<BambuOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                options.Host = config["BAMBU_HOST"]?.Trim() ?? string.Empty;
                options.Serial = config["BAMBU_SERIAL"]?.Trim() ?? string.Empty;
                options.AccessCode = config["BAMBU_ACCESS_CODE"]?.Trim() ?? string.Empty;
                options.OwnerEmail = config["BAMBU_OWNER_EMAIL"]?.Trim() ?? string.Empty;
            });
        services.AddSingleton<PrinterConnection>();
        services.AddSingleton<IPrinterConnection>(p => p.GetRequiredService<PrinterConnection>());
        services.AddSingleton<PrinterFiles>();
        services.AddHostedService<BambuWorker>();
        services.AddScoped<IPrintJobRepository, PrintJobRepository>();
        services.AddSingleton<FluentValidation.IValidator<LogPrintRequest>, LogPrintValidator>();
        services.AddSingleton<FluentValidation.IValidator<UpdatePrintRequest>, UpdatePrintValidator>();
        services.AddScoped<UsageBooker>();
        services.AddScoped<PrintHistoryService>();
    }
}
