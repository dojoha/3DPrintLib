using MQTTnet;
using MQTTnet.Formatter;
using PrintLib.Application.Printing;

namespace PrintLib.Infrastructure.Printer;

/// <summary>The connection settings of the printer (MQTT over TLS, LAN mode).</summary>
internal static class BambuClient
{
    public static MqttClientOptions Options(PrinterConfig printer, string clientSuffix) =>
        new MqttClientOptionsBuilder()
            .WithTcpServer(printer.Host, 8883)
            // The printer only speaks MQTT 3.1.1; MQTTnet would start with 5.0 and be dropped at once.
            .WithProtocolVersion(MqttProtocolVersion.V311)
            .WithClientId($"printlib-{Environment.MachineName}-{clientSuffix}")
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(30))
            .WithCredentials("bblp", printer.AccessCode)
            .WithTlsOptions(tls => tls
                .UseTls()
                // The printer has a certificate of its own authority, so the usual check cannot succeed.
                .WithCertificateValidationHandler(_ => true))
            .Build();

    public static string ReportTopic(PrinterConfig printer) => $"device/{printer.Serial}/report";

    public static string RequestTopic(PrinterConfig printer) => $"device/{printer.Serial}/request";

    public const string PushAll = """{"pushing":{"sequence_id":"0","command":"pushall"}}""";
}
