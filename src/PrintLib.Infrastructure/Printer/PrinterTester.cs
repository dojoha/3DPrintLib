using FluentFTP;
using MQTTnet;
using PrintLib.Application.Printing;

namespace PrintLib.Infrastructure.Printer;

/// <summary>Tries the connection to the printer step by step: MQTT (state) and FTPS (files).</summary>
public sealed class PrinterTester : IPrinterTester
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    public async Task<PrinterTestResult> TestAsync(PrinterConfig config, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(config);
        var (connection, state) = await TryConnectionAsync(config, cancellationToken);
        var (files, count) = await TryFilesAsync(config, cancellationToken);
        return new PrinterTestResult(connection, files, state, count);
    }

#pragma warning disable CA1031 // A test reports every failure as text; it never throws.
    private static async Task<(PrinterTestStep Step, string State)> TryConnectionAsync(PrinterConfig config, CancellationToken cancellationToken)
    {
        try
        {
            using var client = new MqttClientFactory().CreateMqttClient();
            var state = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var report = new BambuReport();
            client.ApplicationMessageReceivedAsync += message =>
            {
                if (report.Apply(System.Buffers.BuffersExtensions.ToArray(message.ApplicationMessage.Payload), DateTime.UtcNow) is { } observation)
                {
                    state.TrySetResult(observation.State);
                }

                return Task.CompletedTask;
            };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Wait);
            await client.ConnectAsync(BambuClient.Options(config, "test"), timeout.Token);
            await client.SubscribeAsync(BambuClient.ReportTopic(config), cancellationToken: timeout.Token);
            await client.PublishStringAsync(BambuClient.RequestTopic(config), BambuClient.PushAll, cancellationToken: timeout.Token);
            var answered = await state.Task.WaitAsync(timeout.Token);
            await client.DisconnectAsync(cancellationToken: CancellationToken.None);
            return (new PrinterTestStep(true, string.Empty), answered);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (new PrinterTestStep(false, "timeout"), string.Empty);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return (new PrinterTestStep(false, exception.Message), string.Empty);
        }
    }

    private static async Task<(PrinterTestStep Step, int Count)> TryFilesAsync(PrinterConfig config, CancellationToken cancellationToken)
    {
        try
        {
            using var client = new AsyncFtpClient(config.Host, "bblp", config.AccessCode, 990);
            client.Config.EncryptionMode = FtpEncryptionMode.Implicit;
            client.Config.ValidateAnyCertificate = true;
            client.Config.ConnectTimeout = 10_000;
            client.Config.ReadTimeout = 10_000;
            client.Config.DataConnectionEncryption = true;
            await client.Connect(cancellationToken);
            var listing = await client.GetListing("/", cancellationToken);
            return (new PrinterTestStep(true, string.Empty), listing.Count(item => item.Type == FtpObjectType.File));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (new PrinterTestStep(false, "timeout"), 0);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return (new PrinterTestStep(false, exception.Message), 0);
        }
    }
#pragma warning restore CA1031
}
