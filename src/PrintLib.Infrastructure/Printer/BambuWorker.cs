using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MQTTnet;
using PrintLib.Application.Common;
using PrintLib.Application.Gcode;
using PrintLib.Application.Printing;
using PrintLib.Application.Users;

namespace PrintLib.Infrastructure.Printer;

/// <summary>
/// Watches the printer (MQTT, LAN mode) and enters every print into the history with the consumption of the sent file.
/// The settings come from the database (Settings → Printer) or, as long as none are saved, from the .env file; a change
/// reconnects at once. Nothing is shown live; only start and end of a print matter.
/// </summary>
internal sealed partial class BambuWorker(
    PrinterRuntime runtime,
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
        // The tracker outlives a lost connection: a print that ends while the connection is gone is still one print.
        var tracker = new PrintTracker();
        GcodeUsageReport? usage = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            var changed = runtime.ChangeToken;
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, changed);
            PrinterConfig printer;
            try
            {
                printer = await ConfigAsync(stoppingToken);
            }
#pragma warning disable CA1031 // The database may not be ready yet; try again.
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogConnectionFailed(string.Empty, exception.Message);
                await Task.Delay(Retry, stoppingToken);
                continue;
            }
#pragma warning restore CA1031

            connection.IsConfigured = printer.IsConfigured;
            connection.IsConnected = false;
            try
            {
                if (!printer.IsConfigured)
                {
                    // Nothing to watch; wait until the settings are saved.
                    await Task.Delay(Timeout.Infinite, linked.Token);
                }

                usage = await WatchAsync(printer, tracker, usage, linked.Token);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (OperationCanceledException)
            {
                // The settings changed: connect anew at once.
                continue;
            }
#pragma warning disable CA1031 // The printer is often switched off; try again later.
            catch (Exception exception)
            {
                LogConnectionFailed(printer.Host, exception.Message);
            }
#pragma warning restore CA1031

            connection.IsConnected = false;
            try
            {
                await Task.Delay(Retry, linked.Token);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                // Changed while waiting: the next round reads the new settings.
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task<PrinterConfig> ConfigAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPrinterSettingsStore>().LoadAsync(cancellationToken)
            ?? runtime.Environment;
    }

    private async Task<GcodeUsageReport?> WatchAsync(
        PrinterConfig printer, PrintTracker tracker, GcodeUsageReport? usage, CancellationToken stoppingToken)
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

        await client.ConnectAsync(BambuClient.Options(printer, "watch"), stoppingToken);
        await client.SubscribeAsync(BambuClient.ReportTopic(printer), cancellationToken: stoppingToken);
        await client.PublishStringAsync(BambuClient.RequestTopic(printer), BambuClient.PushAll, cancellationToken: stoppingToken);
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
                    usage = await files.ReadUsageAsync(printer, tracker.JobName, tracker.FileName, stoppingToken);
                    LogStarted(tracker.JobName, usage?.Filaments.Count ?? 0);
                }

                if (ended is not null)
                {
                    // A print missing its usage (program started during the print) gets it now, if the file is still there.
                    usage ??= await files.ReadUsageAsync(printer, ended.Name, ended.FileName, stoppingToken);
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

    private async Task RecordAsync(PrinterConfig printer, PrintEnd ended, GcodeUsageReport? usage, CancellationToken cancellationToken)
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

    private static async Task<Guid?> OwnerAsync(IServiceProvider services, PrinterConfig printer, CancellationToken cancellationToken)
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

    [LoggerMessage(LogLevel.Warning, "No account found for the prints of the printer (owner e-mail in the settings).")]
    private partial void LogNoOwner();

    [LoggerMessage(LogLevel.Error, "Could not process printer state {State} of {Job}")]
    private partial void LogRecordFailed(Exception exception, string state, string job);
}
