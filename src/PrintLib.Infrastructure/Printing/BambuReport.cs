using System.Text.Json;
using PrintLib.Application.Printing;

namespace PrintLib.Infrastructure.Printing;

/// <summary>
/// The A1 sends complete states only on request and otherwise what changed, so the values are collected.
/// </summary>
public sealed class BambuReport
{
    private string _state = string.Empty;
    private string _name = string.Empty;
    private int _percent;
    private PrinterState? _last;

    /// <returns>The new state, or null if nothing relevant changed.</returns>
    public PrinterState? Apply(ReadOnlyMemory<byte> payload)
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

            // A new job name starts at the beginning, whatever the last one reached.
            var name = Text(print, "subtask_name") ?? Text(print, "gcode_file");
            if (name is not null && name != _name)
            {
                _name = name;
                _percent = 0;
            }

            _state = Text(print, "gcode_state") ?? _state;
            if (print.TryGetProperty("mc_percent", out var percent) && percent.ValueKind == JsonValueKind.Number
                && percent.TryGetInt32(out var value))
            {
                _percent = Math.Clamp(value, 0, 100);
            }
        }
        catch (JsonException)
        {
            return null;
        }

        var state = new PrinterState(_state, _name, _percent);
        if (_state.Length == 0 || state == _last)
        {
            return null;
        }

        _last = state;
        return state;
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            ? text
            : null;
}
