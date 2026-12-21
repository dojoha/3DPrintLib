namespace PrintLib.Infrastructure.Printer;

/// <summary>Bambu Lab printer in LAN mode. Environment variables BAMBU_*; without host, serial and code nothing is watched.</summary>
public sealed class BambuOptions
{
    public string Host { get; set; } = string.Empty;

    public string Serial { get; set; } = string.Empty;

    public string AccessCode { get; set; } = string.Empty;

    /// <summary>The account the prints go to; empty = the first administrator.</summary>
    public string OwnerEmail { get; set; } = string.Empty;

    public bool IsConfigured => Host.Length > 0 && Serial.Length > 0 && AccessCode.Length > 0;
}

/// <summary>Whether the printer is connected; shown in the UI.</summary>
public sealed class PrinterConnection : PrintLib.Application.Printing.IPrinterConnection
{
    private volatile bool _connected;

    public bool IsConfigured { get; set; }

    public bool IsConnected
    {
        get => _connected;
        set => _connected = value;
    }
}
