using Microsoft.Extensions.DependencyInjection;
using PrintLib.Application.Printing;
using PrintLib.Infrastructure.Persistence;

namespace PrintLib.Infrastructure;

internal static class PrintingRegistration
{
    public static void AddPrinting(this IServiceCollection services)
    {
        services.AddScoped<IPrintJobRepository, PrintJobRepository>();
        services.AddSingleton<FluentValidation.IValidator<LogPrintRequest>, LogPrintValidator>();
        services.AddSingleton<FluentValidation.IValidator<UpdatePrintRequest>, UpdatePrintValidator>();
        services.AddScoped<UsageBooker>();
        services.AddScoped<PrintHistoryService>();
    }
}
