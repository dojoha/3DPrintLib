using PrintLib.Application.Printing;

namespace PrintLib.Infrastructure.Printer;

/// <summary>Whether the printer is connected; shown in the UI.</summary>
public sealed class PrinterConnection : IPrinterConnection
{
    private volatile bool _connected;
    private volatile bool _configured;

    public bool IsConfigured
    {
        get => _configured;
        set => _configured = value;
    }

    public bool IsConnected
    {
        get => _connected;
        set => _connected = value;
    }
}

/// <summary>The values of the .env file, and the signal that the saved settings changed.</summary>
public sealed class PrinterRuntime(PrinterConfig environment) : IPrinterRuntime, IDisposable
{
    private CancellationTokenSource _changed = new();

    public PrinterConfig Environment { get; } = environment;

    /// <summary>Is cancelled once when the settings change; ask again for the next one afterwards.</summary>
    public CancellationToken ChangeToken => Volatile.Read(ref _changed).Token;

    public void NotifyChanged()
    {
        var previous = Interlocked.Exchange(ref _changed, new CancellationTokenSource());
        previous.Cancel();
        previous.Dispose();
    }

    public void Dispose() => Volatile.Read(ref _changed).Dispose();
}
