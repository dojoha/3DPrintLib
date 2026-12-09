using System.Text.Json;
using PrintLib.Application.Common;

namespace PrintLib.Application.Printing;

/// <summary>
/// Warnings of a print job are stored as a JSON list of codes with values, so every reader sees them in their own language.
/// Rows from before that hold plain text, which clients show as it is.
/// </summary>
public static class JobWarning
{
    public static Localized Of(string code, object? args = null) => new(code, ErrorArgs.From(args));

    public static string Encode(IReadOnlyCollection<Localized> warnings) =>
        warnings.Count == 0 ? string.Empty : JsonSerializer.Serialize(warnings, JsonSerializerOptions.Web);
}
