using System.IO.Compression;
using System.Text.Json;
using PrintLib.Application.Printing;

namespace PrintLib.Infrastructure.Printing;

/// <summary>The filaments of a 3MF project of Orca Slicer or Bambu Studio.</summary>
public sealed class ProjectReader : IProjectReader
{
    private const int MaximumConfigBytes = 8 * 1024 * 1024;

    public IReadOnlyList<ProjectFilament> ReadFilaments(Stream content)
    {
        try
        {
            using var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
            if (zip.GetEntry("Metadata/project_settings.config") is not { Length: <= MaximumConfigBytes } entry)
            {
                return [];
            }

            using var stream = entry.Open();
            using var document = JsonDocument.Parse(stream);
            var types = Values(document.RootElement, "filament_type");
            var colors = Values(document.RootElement, "filament_colour");
            return [.. Enumerable.Range(0, Math.Max(types.Count, colors.Count)).Select(i => new ProjectFilament(
                Cut(types.ElementAtOrDefault(i), 50), Cut(colors.ElementAtOrDefault(i), 9)))];
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException)
        {
            return [];
        }
    }

    private static List<string> Values(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty)]
            : [];

    private static string Cut(string? text, int length) =>
        text is null ? string.Empty : text.Length > length ? text[..length] : text;
}
