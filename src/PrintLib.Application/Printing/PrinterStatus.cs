namespace PrintLib.Application.Printing;

/// <summary>One slot of the filament changer (AMS) or the external spool.</summary>
/// <param name="Slot">Counted from 1.</param>
/// <param name="ColorHex">"#rrggbb", empty if unknown.</param>
/// <param name="RemainPercent">Null if the printer does not know it (spools without tag).</param>
public sealed record AmsTray(int Slot, string Material, string ColorHex, int? RemainPercent, bool Active);

/// <summary>Everything the printer reports about the print and itself, with partial reports merged.</summary>
public sealed record PrinterStatus(
    string GcodeState,
    string JobName,
    int Percent,
    int? RemainingMinutes,
    int? Layer,
    int? TotalLayers,
    decimal? NozzleTemperature,
    decimal? NozzleTarget,
    decimal? BedTemperature,
    decimal? BedTarget,
    int? SpeedLevel,
    string WifiSignal,
    int ErrorCode,
    IReadOnlyList<AmsTray> Trays)
{
    /// <summary>Whether a print is running or prepared (or paused).</summary>
    public bool IsPrinting => GcodeState.ToUpperInvariant() is "PREPARE" or "RUNNING" or "PAUSE" or "SLICING";
}

public enum PrintEventKind
{
    Finished,
    Failed,
    Paused,
}

public sealed record PrintEvent(PrintEventKind Kind, string JobName, int ErrorCode, DateTime AtUtc);

public static class PrintEvents
{
    /// <summary>The error code as the printer's documentation writes it, for example "0500_400C".</summary>
    public static string FormatError(int code) =>
        code.ToString("X8", System.Globalization.CultureInfo.InvariantCulture).Insert(4, "_");

    /// <summary>The event that the change of the printer state means, if any. The first state after connecting is no change.</summary>
    public static PrintEventKind? Detect(string? previous, string current)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (string.IsNullOrEmpty(previous))
        {
            return null;
        }

        var before = previous.ToUpperInvariant();
        var now = current.ToUpperInvariant();
        if (before == now)
        {
            return null;
        }

        var busy = before is "PREPARE" or "RUNNING" or "PAUSE" or "SLICING";
        return now switch
        {
            "FINISH" when busy => PrintEventKind.Finished,
            "FAILED" when busy => PrintEventKind.Failed,
            "PAUSE" when before is "RUNNING" => PrintEventKind.Paused,
            _ => null,
        };
    }
}

/// <summary>Sends a message to the user outside of the browser (for example a push service).</summary>
public interface IPrintNotifier
{
    Task NotifyAsync(PrintEvent printEvent, CancellationToken cancellationToken);
}

/// <summary>The latest status of the printer, kept in memory; the printer is the only source.</summary>
public sealed class PrinterStatusStore(TimeProvider time)
{
    private readonly Lock _gate = new();
    private PrinterStatus? _status;
    private PrintEvent? _lastEvent;

    public PrinterStatus? Status
    {
        get
        {
            lock (_gate)
            {
                return _status;
            }
        }
    }

    public PrintEvent? LastEvent
    {
        get
        {
            lock (_gate)
            {
                return _lastEvent;
            }
        }
    }

    public void Publish(PrinterStatus status)
    {
        lock (_gate)
        {
            _status = status;
        }
    }

    public PrintEvent Record(PrintEventKind kind, string jobName, int errorCode)
    {
        var printEvent = new PrintEvent(kind, jobName, errorCode, time.GetUtcNow().UtcDateTime);
        lock (_gate)
        {
            _lastEvent = printEvent;
        }

        return printEvent;
    }

    /// <summary>Forgets the status when the connection is lost, so that nothing stale is shown.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _status = null;
        }
    }
}
