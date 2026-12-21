using System.Text.Json;
using PrintLib.Application.Printing;

namespace PrintLib.Infrastructure.Printer;

/// <summary>
/// The A1 sends the complete state only on request and otherwise what changed, so the values are collected.
/// Only what recognises a print is kept: state, name of the job and file, progress.
/// </summary>
public sealed class BambuReport
{
    private string _state = string.Empty;
    private string _name = string.Empty;
    private string _file = string.Empty;
    private int _percent;

    /// <returns>The collected values after this message, or null if the message carries no state.</returns>
    public PrinterObservation? Apply(ReadOnlyMemory<byte> payload, DateTime nowUtc)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("print", out var print)
                || print.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            _name = Text(print, "subtask_name") ?? _name;
            _file = Text(print, "gcode_file") ?? _file;
            _state = Text(print, "gcode_state") ?? _state;
            if (print.TryGetProperty("mc_percent", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var percent))
            {
                _percent = Math.Clamp(percent, 0, 100);
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return _state.Length == 0 ? null : new PrinterObservation(_state, _name, _file, _percent, nowUtc);
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            ? text
            : null;
}
