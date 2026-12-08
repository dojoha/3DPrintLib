using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PrintLib.Orca;

internal static class Commands
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// The post processing script of the slicer. It never fails: an unreachable library must not block slicing.
    /// </summary>
    public static async Task<int> PostAsync(string[] args, Settings settings, Action<string> log)
    {
        try
        {
            var dryRun = args.Contains("--dry-run");
            // The slicer appends the path of the G-code as the last argument.
            var path = args.LastOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal))
                ?? throw new InvalidOperationException("Kein G-Code-Pfad übergeben.");
            var summary = GcodeParser.ParseFile(path);
            var name = JobName(path, settings.NamePattern);
            if (summary.Filaments.Count == 0)
            {
                log($"Keine Verbrauchswerte in {path} gefunden.");
            }

            var report = new { jobName = name, filaments = summary.Filaments, printTimeSeconds = summary.PrintTimeSeconds };
            if (dryRun)
            {
                Console.WriteLine(JsonSerializer.Serialize(report, Json));
                return 0;
            }

            if (settings.Url.Length == 0 || settings.Token.Length == 0)
            {
                throw new InvalidOperationException($"Adresse oder Token fehlen ({Settings.FileName}).");
            }

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{settings.Url}/api/slicer/report")
            {
                Content = JsonContent.Create(report, options: Json),
            };
            request.Headers.Add("X-PrintLib-Token", settings.Token);
            using var response = await client.SendAsync(request);
            log(response.IsSuccessStatusCode
                ? $"Gemeldet: {name}, {summary.Filaments.Sum(f => f.Grams)} g."
                : $"Die Lib hat die Meldung für {name} abgelehnt: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }
#pragma warning disable CA1031 // See the summary: whatever happens, the slicer goes on.
        catch (Exception exception)
        {
            log($"Fehler: {exception.Message}");
        }
#pragma warning restore CA1031

        return 0;
    }

    /// <summary>
    /// The G-code lies in a temporary file; the slicer tells the intended name in SLIC3R_PP_OUTPUT_NAME.
    /// </summary>
    internal static string JobName(string path, string pattern)
    {
        var output = Environment.GetEnvironmentVariable("SLIC3R_PP_OUTPUT_NAME");
        var name = Path.GetFileName(string.IsNullOrEmpty(output) ? path : output);
        if (pattern.Length == 0)
        {
            return name;
        }

        var match = Regex.Match(name, pattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        return match.Success ? match.Value : name;
    }

    /// <summary>Downloads a project and starts the slicer with it. Also handles printlib:// links.</summary>
    public static async Task<int> OpenAsync(string address, Settings settings, Action<string> log)
    {
        try
        {
            if (address.StartsWith("printlib:", StringComparison.OrdinalIgnoreCase))
            {
                var at = address.IndexOf("file=", StringComparison.Ordinal);
                address = at < 0 ? string.Empty : Uri.UnescapeDataString(address[(at + 5)..]);
            }

            // Any web page can call a registered protocol, so only the configured library is trusted.
            if (settings.Url.Length == 0 || !address.StartsWith($"{settings.Url}/api/slicer/download/", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Die Adresse gehört nicht zur konfigurierten Lib: {address}");
            }

            var name = Path.GetFileName(Uri.UnescapeDataString(new Uri(address).AbsolutePath));
            if (!name.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new InvalidOperationException($"Kein gültiger Dateiname: {name}");
            }

            var folder = Directory.CreateDirectory(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PrintLib", "projects"));
            var target = Path.Combine(folder.FullName, name);
            using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            await using (var source = await client.GetStreamAsync(address))
            await using (var file = File.Create(target))
            {
                await source.CopyToAsync(file);
            }

            using var process = Process.Start(new ProcessStartInfo(settings.OrcaPath) { ArgumentList = { target } });
            log($"Geöffnet: {target}");
            return 0;
        }
#pragma warning disable CA1031 // Reported in the log; there is no window to show it in.
        catch (Exception exception)
        {
            log($"Fehler: {exception.Message}");
            return 1;
        }
#pragma warning restore CA1031
    }

    /// <summary>Makes printlib:// links of the browser start this program.</summary>
    public static int Register(Action<string> log)
    {
        var program = Environment.ProcessPath!;
        if (OperatingSystem.IsWindows())
        {
            const string key = @"HKCU\Software\Classes\printlib";
            Reg("add", key, "/ve", "/d", "URL:PrintLib", "/f");
            Reg("add", key, "/v", "URL Protocol", "/d", string.Empty, "/f");
            Reg("add", $@"{key}\shell\open\command", "/ve", "/d", $"\"{program}\" open \"%1\"", "/f");
        }
        else
        {
            var folder = Directory.CreateDirectory(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "applications"));
            File.WriteAllText(Path.Combine(folder.FullName, "printlib-orca.desktop"),
                $"[Desktop Entry]\nType=Application\nName=PrintLib\nExec=\"{program}\" open %u\nMimeType=x-scheme-handler/printlib;\nNoDisplay=true\n");
            using var process = Process.Start("xdg-mime", ["default", "printlib-orca.desktop", "x-scheme-handler/printlib"]);
            process.WaitForExit();
        }

        log("printlib:// ist registriert.");
        return 0;
    }

    private static void Reg(params string[] arguments)
    {
        using var process = Process.Start("reg.exe", arguments);
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("Die Registrierung ist fehlgeschlagen.");
        }
    }
}
