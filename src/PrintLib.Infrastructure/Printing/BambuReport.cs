using System.Globalization;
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
    private int _errorCode;
    private int? _remaining;
    private int? _layer;
    private int? _totalLayers;
    private decimal? _nozzle;
    private decimal? _nozzleTarget;
    private decimal? _bed;
    private decimal? _bedTarget;
    private int? _speed;
    private string _wifi = string.Empty;
    private int _activeTray = -1;
    private readonly SortedDictionary<int, TrayValues> _trays = [];
    private PrinterState? _last;

    /// <summary>All values collected so far.</summary>
    public PrinterStatus Status => new(
        _state, _name, _percent, _remaining, _layer, _totalLayers, _nozzle, _nozzleTarget, _bed, _bedTarget, _speed,
        _wifi, _errorCode,
        [.. _trays.Select(t => new AmsTray(t.Key + 1, t.Value.Material, t.Value.Color, t.Value.Remain, t.Key == _activeTray))]);

    /// <returns>The new state for the bookkeeping, or null if nothing relevant changed.</returns>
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
                _errorCode = 0;
            }

            _state = Text(print, "gcode_state") ?? _state;
            if (Number(print, "mc_percent") is { } value)
            {
                _percent = Math.Clamp(value, 0, 100);
            }

            _errorCode = Number(print, "print_error") ?? _errorCode;
            _remaining = Number(print, "mc_remaining_time") ?? _remaining;
            _layer = Number(print, "layer_num") ?? _layer;
            _totalLayers = Number(print, "total_layer_num") ?? _totalLayers;
            _nozzle = Decimal(print, "nozzle_temper") ?? _nozzle;
            _nozzleTarget = Decimal(print, "nozzle_target_temper") ?? _nozzleTarget;
            _bed = Decimal(print, "bed_temper") ?? _bed;
            _bedTarget = Decimal(print, "bed_target_temper") ?? _bedTarget;
            _speed = Number(print, "spd_lvl") ?? _speed;
            _wifi = Text(print, "wifi_signal") ?? _wifi;
            if (print.TryGetProperty("ams", out var ams) && ams.ValueKind == JsonValueKind.Object)
            {
                ApplyAms(ams);
            }
        }
        catch (JsonException)
        {
            return null;
        }

        var state = new PrinterState(_state, _name, _percent, _errorCode);
        if (_state.Length == 0 || state == _last)
        {
            return null;
        }

        _last = state;
        return state;
    }

    private void ApplyAms(JsonElement ams)
    {
        if (Text(ams, "tray_now") is { } now && int.TryParse(now, CultureInfo.InvariantCulture, out var active))
        {
            // 254 is the external spool, 255 none; the others count the trays of all units.
            _activeTray = active is >= 0 and < 254 ? active : -1;
        }

        if (!ams.TryGetProperty("ams", out var units) || units.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var unit in units.EnumerateArray())
        {
            var unitId = Text(unit, "id") is { } id && int.TryParse(id, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
            if (!unit.TryGetProperty("tray", out var trays) || trays.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var tray in trays.EnumerateArray())
            {
                if (Text(tray, "id") is not { } trayId || !int.TryParse(trayId, CultureInfo.InvariantCulture, out var slot))
                {
                    continue;
                }

                var key = (unitId * 4) + slot;
                _trays.TryGetValue(key, out var values);
                values ??= new TrayValues();
                values.Material = Text(tray, "tray_type") ?? values.Material;
                if (Text(tray, "tray_color") is { Length: >= 6 } color)
                {
                    values.Color = "#" + color[..6].ToLowerInvariant();
                }

                if (tray.TryGetProperty("remain", out _))
                {
                    var remain = Number(tray, "remain");
                    values.Remain = remain is >= 0 and <= 100 ? remain : null;
                }

                _trays[key] = values;
            }
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    private static int? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;

    private static decimal? Decimal(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number)
            ? Math.Round(number, 1)
            : null;

    private sealed class TrayValues
    {
        public string Material { get; set; } = string.Empty;

        public string Color { get; set; } = string.Empty;

        public int? Remain { get; set; }
    }
}
