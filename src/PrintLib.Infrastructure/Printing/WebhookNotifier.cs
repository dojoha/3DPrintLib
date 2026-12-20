using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PrintLib.Application.Printing;

namespace PrintLib.Infrastructure.Printing;

/// <summary>Environment variables PRINT_NOTIFY_*. Empty address = no message.</summary>
public sealed class NotifyOptions
{
    public string Url { get; set; } = string.Empty;

    /// <summary>"de" or "en".</summary>
    public string Language { get; set; } = "de";

    public bool IsConfigured => Uri.TryCreate(Url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
}

/// <summary>
/// Posts the message as plain text to an address. That is what push services like ntfy expect,
/// and most other services can take it as a webhook.
/// </summary>
internal sealed partial class WebhookNotifier(
    IHttpClientFactory clients, IOptions<NotifyOptions> options, ILogger<WebhookNotifier> logger) : IPrintNotifier
{
    public const string ClientName = "notify";

    [GeneratedRegex(@"^PL-[0-9A-Fa-f]+_")]
    private static partial Regex CodePrefix();

    public static string Message(PrintEvent printEvent, string language)
    {
        ArgumentNullException.ThrowIfNull(printEvent);
        var name = CodePrefix().Replace(printEvent.JobName, string.Empty);
        name = name.Length == 0 ? printEvent.JobName : name;
        var german = !string.Equals(language, "en", StringComparison.OrdinalIgnoreCase);
        var error = printEvent.ErrorCode > 0 ? $" ({(german ? "Fehler" : "error")} {PrintEvents.FormatError(printEvent.ErrorCode)})" : string.Empty;
        return printEvent.Kind switch
        {
            PrintEventKind.Finished => german ? $"Druck fertig: {name}" : $"Print finished: {name}",
            PrintEventKind.Failed => german ? $"Druck fehlgeschlagen: {name}{error}" : $"Print failed: {name}{error}",
            _ => german ? $"Druck pausiert: {name}{error}" : $"Print paused: {name}{error}",
        };
    }

    public async Task NotifyAsync(PrintEvent printEvent, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return;
        }

        try
        {
            using var content = new StringContent(Message(printEvent, settings.Language));
            content.Headers.ContentType = new MediaTypeHeaderValue("text/plain") { CharSet = "utf-8" };
            using var response = await clients.CreateClient(ClientName).PostAsync(new Uri(settings.Url), content, cancellationToken);
            response.EnsureSuccessStatusCode();
        }
#pragma warning disable CA1031 // The message is a courtesy; a failed one must not disturb the bookkeeping.
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailed(exception.Message);
        }
#pragma warning restore CA1031
    }

    [LoggerMessage(LogLevel.Warning, "Could not send the print message: {Reason}")]
    private partial void LogFailed(string reason);
}
