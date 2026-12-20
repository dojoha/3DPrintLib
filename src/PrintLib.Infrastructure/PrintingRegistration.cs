using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PrintLib.Application.Printing;
using PrintLib.Infrastructure.Persistence;
using PrintLib.Infrastructure.Printing;

namespace PrintLib.Infrastructure;

internal static class PrintingRegistration
{
    public static void AddPrinting(this IServiceCollection services)
    {
        services.AddOptions<PrintingOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                if (config["PRINT_ABORT_BOOKING"] is { Length: > 0 } mode)
                {
                    options.AbortBooking = Enum.Parse<AbortBooking>(mode, ignoreCase: true);
                }

                if (config["SLICER_NAME_PATTERN"] is { Length: > 0 } pattern)
                {
                    options.NamePattern = pattern;
                }
            })
            .Validate(o => IsPattern(o.NamePattern), "SLICER_NAME_PATTERN must be a regular expression with one group.")
            .ValidateOnStart();

        services.AddOptions<BambuOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                options.Host = config["BAMBU_HOST"]?.Trim() ?? string.Empty;
                options.Serial = config["BAMBU_SERIAL"]?.Trim() ?? string.Empty;
                options.AccessCode = config["BAMBU_ACCESS_CODE"]?.Trim() ?? string.Empty;
                options.CertificateSha256 = config["BAMBU_CERT_SHA256"]?.Trim() ?? string.Empty;
            });

        services.AddOptions<NotifyOptions>()
            .Configure<IConfiguration>((options, config) =>
            {
                options.Url = config["PRINT_NOTIFY_URL"]?.Trim() ?? string.Empty;
                options.Language = config["PRINT_NOTIFY_LANGUAGE"]?.Trim() is { Length: > 0 } language ? language : "de";
            })
            .Validate(o => o.Url.Length == 0 || o.IsConfigured, "PRINT_NOTIFY_URL must be an http or https address.")
            .ValidateOnStart();
        services.AddHttpClient(WebhookNotifier.ClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<IPrintNotifier, WebhookNotifier>();
        services.AddSingleton<PrinterStatusStore>();
        services.AddSingleton<PrinterConnection>();
        services.AddSingleton<IPrinterConnection>(p => p.GetRequiredService<PrinterConnection>());
        services.AddSingleton<IProjectReader, ProjectReader>();
        services.AddScoped<IPrintJobRepository, PrintJobRepository>();
        services.AddScoped<ConsumptionBooker>();
        services.AddScoped<PrintJobService>();
        services.AddSingleton<FluentValidation.IValidator<LogPrintRequest>, LogPrintValidator>();
        services.AddScoped<PrintHistoryService>();
        services.AddScoped<PrinterMonitor>();
        services.AddHostedService<BambuWorker>();
    }

    private static bool IsPattern(string pattern)
    {
        try
        {
            return new Regex(pattern, RegexOptions.None, TimeSpan.FromSeconds(1)).GetGroupNumbers().Length > 1;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
