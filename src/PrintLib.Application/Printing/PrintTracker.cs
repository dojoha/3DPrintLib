using PrintLib.Application.Gcode;

namespace PrintLib.Application.Printing;

/// <summary>What the printer reports: state ("RUNNING", "FINISH" …), the name of the job and its file, progress.</summary>
public sealed record PrinterObservation(string State, string JobName, string FileName, int Percent, DateTime AtUtc);

public sealed record PrintEnd(string Name, string FileName, bool Succeeded, int Percent, DateTime? StartedAtUtc, DateTime FinishedAtUtc);

/// <summary>
/// Recognises start and end of a print from the states of the printer. The printer keeps reporting "FINISH" until the
/// next print, so only the change from printing to the end counts: one print, one end.
/// </summary>
public sealed class PrintTracker
{
    private string? _name;
    private string _fileName = string.Empty;
    private DateTime? _started;
    private int _percent;
    private bool _printing;
    private bool _seenIdle;

    /// <summary>A print is running that was seen starting or running.</summary>
    public bool IsPrinting => _printing;

    public string FileName => _fileName;

    public string JobName => _name ?? string.Empty;

    /// <returns>Whether a new print began, and the end of the print if one ended.</returns>
    public (bool Started, PrintEnd? Ended) Observe(PrinterObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        var state = observation.State.ToUpperInvariant();
        var active = state is "PREPARE" or "RUNNING" or "PAUSE" or "SLICING";
        if (active)
        {
            var isNew = !_printing
                || (_name is { Length: > 0 } && observation.JobName.Length > 0 && !string.Equals(_name, observation.JobName, StringComparison.Ordinal));
            if (isNew)
            {
                _printing = true;
                _percent = 0;
                // Only a print seen starting has a known start; otherwise the program was started during the print.
                _started = _seenIdle ? observation.AtUtc : null;
            }

            if (observation.JobName.Length > 0)
            {
                _name = observation.JobName;
            }

            if (observation.FileName.Length > 0)
            {
                _fileName = observation.FileName;
            }

            _percent = Math.Max(_percent, observation.Percent);
            return (isNew, null);
        }

        if (state.Length > 0)
        {
            _seenIdle = true;
        }

        if (!_printing || state is not ("FINISH" or "FAILED" or "IDLE"))
        {
            return (false, null);
        }

        var ended = new PrintEnd(
            _name ?? string.Empty, _fileName, state == "FINISH", state == "FINISH" ? 100 : _percent, _started, observation.AtUtc);
        _printing = false;
        _name = null;
        _fileName = string.Empty;
        return (false, ended);
    }
}

/// <summary>Turns a finished print of the printer and the consumption of its file into an entry for the history.</summary>
public static class PrinterPrints
{
    public static ReportedPrint Create(string serial, PrintEnd end, GcodeUsageReport? report)
    {
        ArgumentNullException.ThrowIfNull(end);
        var share = end.Succeeded ? 1m : Math.Clamp(end.Percent, 0, 100) / 100m;
        var lines = report?.Filaments.Select(f => new UsageLineRequest(
            f.Slot,
            f.Type,
            f.ColorHex,
            null,
            Math.Round((f.BestGrams ?? 0) * share, 2),
            Math.Round(f.Millimetres * share, 2),
            0,
            f.FooterCost is { } cost ? Math.Round(cost * share, 2) : null,
            f.Deviates)).ToList() ?? [];

        var note = end.Succeeded ? string.Empty : $"Abgebrochen bei {end.Percent} %";
        if (report is null)
        {
            note = (note + " Verbrauch nicht ermittelt: Datei vom Drucker nicht gelesen.").Trim();
        }

        var measured = end.StartedAtUtc is { } start ? (int?)Math.Round((end.FinishedAtUtc - start).TotalSeconds) : null;
        var name = end.Name.Length > 0 ? end.Name : end.FileName;
        return new ReportedPrint(
            name,
            $"{serial}|{name}|{end.FinishedAtUtc:yyyyMMddHHmmss}",
            end.Succeeded,
            end.StartedAtUtc,
            end.FinishedAtUtc,
            measured is > 0 ? measured : report?.PrintSeconds,
            note,
            lines);
    }
}
