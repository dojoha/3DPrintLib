using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace PrintLib.Application.Printing;

/// <summary>
/// The code stands at the beginning of the file name: slicers append things to a name and printers may cut
/// off its end.
/// </summary>
public static class JobCode
{
    public const string DefaultPattern = "PL-([0-9A-F]{8})";

    public static string Create() => Convert.ToHexString(RandomNumberGenerator.GetBytes(4));

    public static string? Find(string? name, string pattern = DefaultPattern)
    {
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        var match = Regex.Match(name, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        return match.Success && match.Groups.Count > 1 ? match.Groups[1].Value.ToUpperInvariant() : null;
    }

    public static string FileName(string code, string projectName)
    {
        var safe = new string([.. projectName.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_')]);
        return $"PL-{code}_{(safe.Length > 60 ? safe[..60] : safe)}.3mf";
    }

    /// <summary>
    /// The project name inside a name reported by slicer or printer, without extensions and without the
    /// "_PLA_1h2m" that the default file name format of the slicer appends.
    /// </summary>
    public static string ProjectName(string name)
    {
        var stem = Path.GetFileName(name.Replace('\\', '/'));
        foreach (var extension in (string[])[".gcode", ".3mf", ".gcode"])
        {
            if (stem.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                stem = stem[..^extension.Length];
            }
        }

        return Regex.Replace(
            stem, @"_[A-Za-z0-9+\-]+_(\d+d)?(\d+h)?(\d+m)?(\d+s)?$", string.Empty, RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));
    }
}
