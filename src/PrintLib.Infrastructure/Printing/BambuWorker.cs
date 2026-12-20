using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Formatter;
using PrintLib.Application.Printing;

namespace PrintLib.Infrastructure.Printing;

/// <summary>Connection to a Bambu Lab printer in LAN mode. Environment variables BAMBU_*.</summary>
public sealed class BambuOptions
{
    public string Host { get; set; } = string.Empty;

    public string Serial { get; set; } = string.Empty;

    public string AccessCode { get; set; } = string.Empty;

    /// <summary>Optional fingerprint of the certificate of the printer; without it any certificate is accepted.</summary>
    public string CertificateSha256 { get; set; } = string.Empty;

    public bool IsConfigured => Host.Length > 0 && Serial.Length > 0 && AccessCode.Length > 0;
}

/// <summary>Shown in the UI.</summary>
public sealed class PrinterConnection : IPrinterConnection
{
    public bool IsConfigured { get; set; }

    public bool IsConnected { get; set; }
}

/// <summary>Watches the printer and books finished prints.</summary>
internal sealed partial class BambuWorker(
    IOptions<BambuOptions> options,
    PrinterConnection connection,
    PrinterStatusStore store,
    IPrintNotifier notifier,
    IServiceScopeFactory scopes,
    ILogger<BambuWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var printer = options.Value;
        connection.IsConfigured = printer.IsConfigured;
        if (!printer.IsConfigured)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await WatchAsync(printer, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
#pragma warning disable CA1031 // The printer is often switched off; try again later.
            catch (Exception exception)
            {
                LogConnectionFailed(printer.Host, exception.Message);
            }
#pragma warning restore CA1031

            connection.IsConnected = false;
            store.Clear();
            await Task.Delay(Retry, stoppingToken);
        }
    }

    private async Task WatchAsync(BambuOptions printer, CancellationToken stoppingToken)
    {
        var report = new BambuReport();
        // The handler only queues; states are processed one after the other.
        var states = Channel.CreateUnbounded<Update>();
        string? previous = null;
        using var client = new MqttClientFactory().CreateMqttClient();
        client.ApplicationMessageReceivedAsync += message =>
        {
            var state = report.Apply(System.Buffers.BuffersExtensions.ToArray(message.ApplicationMessage.Payload));
            var status = report.Status;
            if (status.GcodeState.Length > 0)
            {
                store.Publish(status);
            }

            PrintEvent? printEvent = null;
            if (status.GcodeState.Length > 0)
            {
                if (PrintEvents.Detect(previous, status.GcodeState) is { } kind)
                {
                    printEvent = store.Record(kind, status.JobName, status.ErrorCode);
                }

                previous = status.GcodeState;
            }

            if (state is not null || printEvent is not null)
            {
                states.Writer.TryWrite(new Update(state, printEvent));
            }

            return Task.CompletedTask;
        };
        client.DisconnectedAsync += e =>
        {
            LogDisconnected(printer.Host, e.Reason.ToString(), e.ReasonString ?? e.Exception?.Message ?? string.Empty);
            states.Writer.TryComplete();
            return Task.CompletedTask;
        };

        var settings = new MqttClientOptionsBuilder()
            .WithTcpServer(printer.Host, 8883)
            // The printer only speaks MQTT 3.1.1; MQTTnet would start with 5.0 and be dropped at once.
            .WithProtocolVersion(MqttProtocolVersion.V311)
            .WithClientId($"printlib-{Environment.MachineName}")
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(30))
            .WithCredentials("bblp", printer.AccessCode)
            .WithTlsOptions(tls => tls
                .UseTls()
                // The printer has a certificate of its own authority, so the usual check cannot succeed.
                .WithCertificateValidationHandler(e => IsAccepted(printer, e.Certificate)))
            .Build();
        await client.ConnectAsync(settings, stoppingToken);
        await client.SubscribeAsync($"device/{printer.Serial}/report", cancellationToken: stoppingToken);
        await client.PublishStringAsync(
            $"device/{printer.Serial}/request", """{"pushing":{"sequence_id":"0","command":"pushall"}}""",
            cancellationToken: stoppingToken);
        connection.IsConnected = true;
        LogConnected(printer.Host);

        await foreach (var update in states.Reader.ReadAllAsync(stoppingToken))
        {
            var state = update.State ?? new PrinterState(string.Empty, string.Empty, 0);
            try
            {
                if (update.State is not null)
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<PrinterMonitor>().HandleAsync(update.State, stoppingToken);
                }

                if (update.Event is not null)
                {
                    await notifier.NotifyAsync(update.Event, stoppingToken);
                }
            }
#pragma warning disable CA1031 // A failed booking must not end the watching; the job stays unbooked.
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogStateFailed(exception, state.GcodeState, state.JobName);
            }
#pragma warning restore CA1031
        }
    }

    private sealed record Update(PrinterState? State, PrintEvent? Event);

    private static bool IsAccepted(BambuOptions printer, X509Certificate certificate) =>
        printer.CertificateSha256.Length == 0
        || string.Equals(
            certificate.GetCertHashString(HashAlgorithmName.SHA256),
            printer.CertificateSha256.Replace(":", string.Empty, StringComparison.Ordinal),
            StringComparison.OrdinalIgnoreCase);

    [LoggerMessage(LogLevel.Information, "Connected to the printer at {Host}")]
    private partial void LogConnected(string host);

    [LoggerMessage(LogLevel.Warning, "The printer at {Host} closed the connection: {Reason} {Detail}")]
    private partial void LogDisconnected(string host, string reason, string detail);

    [LoggerMessage(LogLevel.Warning, "No connection to the printer at {Host}: {Reason}")]
    private partial void LogConnectionFailed(string host, string reason);

    [LoggerMessage(LogLevel.Error, "Could not process printer state {State} of {Job}")]
    private partial void LogStateFailed(Exception exception, string state, string job);
}
