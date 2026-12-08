using System.Text.Json;

namespace PrintLib.Orca;

/// <summary>
/// From "printlib-orca.json" next to the program; environment variables take precedence.
/// </summary>
internal sealed record Settings(string Url, string Token, string OrcaPath, string NamePattern)
{
    public const string FileName = "printlib-orca.json";

    public static Settings Load(string directory)
    {
        var file = Path.Combine(directory, FileName);
        var values = File.Exists(file)
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? []
            : [];
        var ignoreCase = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);

        string Value(string variable, string key, string fallback = "") =>
            Environment.GetEnvironmentVariable(variable) is { Length: > 0 } value
                ? value
                : ignoreCase.GetValueOrDefault(key) is { Length: > 0 } configured ? configured : fallback;

        return new Settings(
            Value("PRINTLIB_URL", "url").TrimEnd('/'),
            Value("PRINTLIB_TOKEN", "token"),
            Value("PRINTLIB_ORCA_PATH", "orcaPath", DefaultOrcaPath),
            // Empty: the server finds the code of the job in the name itself.
            Value("PRINTLIB_NAME_PATTERN", "namePattern"));
    }

    private static string DefaultOrcaPath => OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "OrcaSlicer", "orca-slicer.exe")
        : "orca-slicer";
}
