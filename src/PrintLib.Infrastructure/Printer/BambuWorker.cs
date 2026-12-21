using System.Security.Cryptography.X509Certificates;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Formatter;
using PrintLib.Application.Common;
using PrintLib.Application.Gcode;
using PrintLib.Application.Printing;
using PrintLib.Application.Users;

namespace PrintLib.Infrastructure.Printer;

/// <summary>
/// Watches the printer (MQTT, LAN mode) and enters every print into the history with the consumption of the sent file.
/// Nothing is shown live; only start and end of a print matter.
/// </summary>
internal sealed partial class BambuWorker(
    IOptions<BambuOptions> options,
    PrinterConnection connection,
    PrinterFiles files,
    IServiceScopeFactory scopes,
    TimeProvider time,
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

        // The tracker outlives a lost connection: a print that ends while the connection is gone is still one print.
        var tracker = new PrintTracker();
        GcodeUsageReport? usage = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                usage = await WatchAsync(printer, tracker, usage, stoppingToken);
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
            await Task.Delay(Retry, stoppingToken);
        }
    }

    private async Task<GcodeUsageReport?> WatchAsync(
        BambuOptions printer, PrintTracker tracker, GcodeUsageReport? usage, CancellationToken stoppingToken)
    {
        var report = new BambuReport();
        // The handler only queues; the observations are processed one after the other.
        var observations = Channel.CreateUnbounded<PrinterObservation>();
        using var client = new MqttClientFactory().CreateMqttClient();
        client.ApplicationMessageReceivedAsync += message =>
        {
            var payload = System.Buffers.BuffersExtensions.ToArray(message.ApplicationMessage.Payload);
            if (report.Apply(payload, time.GetUtcNow().UtcDateTime) is { } observation)
            {
                observations.Writer.TryWrite(observation);
            }

            return Task.CompletedTask;
        };
        client.DisconnectedAsync += e =>
        {
            LogDisconnected(printer.Host, e.Reason.ToString(), e.ReasonString ?? e.Exception?.Message ?? string.Empty);
            observations.Writer.TryComplete();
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
                .WithCertificateValidationHandler(e => e.Certificate is X509Certificate))
            .Build();
        await client.ConnectAsync(settings, stoppingToken);
        await client.SubscribeAsync($"device/{printer.Serial}/report", cancellationToken: stoppingToken);
        await client.PublishStringAsync(
            $"device/{printer.Serial}/request", """{"pushing":{"sequence_id":"0","command":"pushall"}}""",
            cancellationToken: stoppingToken);
        connection.IsConnected = true;
        LogConnected(printer.Host);

        await foreach (var observation in observations.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                var (started, ended) = tracker.Observe(observation);
                if (started)
                {
                    usage = null;
                    usage = await files.ReadUsageAsync(tracker.JobName, tracker.FileName, stoppingToken);
                    LogStarted(tracker.JobName, usage?.Filaments.Count ?? 0);
                }

                if (ended is not null)
                {
                    // A print missing its usage (program started during the print) gets it now, if the file is still there.
                    usage ??= await files.ReadUsageAsync(ended.Name, ended.FileName, stoppingToken);
                    await RecordAsync(printer, ended, usage, stoppingToken);
                    usage = null;
                }
            }
#pragma warning disable CA1031 // One failed entry must not end the watching.
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogRecordFailed(exception, observation.State, observation.JobName);
            }
#pragma warning restore CA1031
        }

        return usage;
    }

    private async Task RecordAsync(BambuOptions printer, PrintEnd ended, GcodeUsageReport? usage, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var owner = await OwnerAsync(scope.ServiceProvider, printer, cancellationToken);
        if (owner is null)
        {
            LogNoOwner();
            return;
        }

        scope.ServiceProvider.GetRequiredService<UserContext>().Id = owner;
        var history = scope.ServiceProvider.GetRequiredService<PrintHistoryService>();
        var print = PrinterPrints.Create(printer.Serial, ended, usage);
        print = print with { Lines = await history.SuggestSpoolsAsync(print.Lines, cancellationToken) };
        var job = await history.RecordAsync(print, cancellationToken);
        LogRecorded(job.ProjectName, ended.Succeeded, job.Usage.Sum(job.TotalGrams));
    }

    private static async Task<Guid?> OwnerAsync(IServiceProvider services, BambuOptions printer, CancellationToken cancellationToken)
    {
        var users = services.GetRequiredService<IUserStore>();
        if (printer.OwnerEmail.Length > 0)
        {
            return (await users.FindByEmailAsync(printer.OwnerEmail, cancellationToken))?.Id;
        }

        return (await users.ListAsync(cancellationToken)).FirstOrDefault(u => u.IsAdmin && !u.IsDisabled)?.Id;
    }

    [LoggerMessage(LogLevel.Information, "Connected to the printer at {Host}")]
    private partial void LogConnected(string host);

    [LoggerMessage(LogLevel.Warning, "The printer at {Host} closed the connection: {Reason} {Detail}")]
    private partial void LogDisconnected(string host, string reason, string detail);

    [LoggerMessage(LogLevel.Warning, "No connection to the printer at {Host}: {Reason}")]
    private partial void LogConnectionFailed(string host, string reason);

    [LoggerMessage(LogLevel.Information, "Print {Job} started; {Filaments} filaments read from the file.")]
    private partial void LogStarted(string job, int filaments);

    [LoggerMessage(LogLevel.Information, "Print {Job} entered (success: {Succeeded}, {Grams} g).")]
    private partial void LogRecorded(string job, bool succeeded, decimal grams);

    [LoggerMessage(LogLevel.Warning, "No account found for the prints of the printer (BAMBU_OWNER_EMAIL).")]
    private partial void LogNoOwner();

    [LoggerMessage(LogLevel.Error, "Could not process printer state {State} of {Job}")]
    private partial void LogRecordFailed(Exception exception, string state, string job);
}
