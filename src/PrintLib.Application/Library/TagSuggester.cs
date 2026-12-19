using System.Globalization;
using System.Text.RegularExpressions;

namespace PrintLib.Application.Library;

/// <summary>Suggests tags from the folder and file names of files that are about to be added.</summary>
public static partial class TagSuggester
{
    private const int MaximumSuggestions = 8;
    private const int MaximumTagLength = 50;

    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
    {
        "stl", "3mf", "gcode", "obj", "final", "copy", "kopie", "neu", "new", "old", "alt", "test", "teil", "part", "model",
        "modell", "file", "datei", "print", "druck", "fixed", "repaired", "version", "the", "and", "und", "der", "die", "das",
        "for", "von", "mit", "with", "files", "upload", "downloads", "download", "library", "bibliothek", "projekt", "project",
    };

    /// <param name="paths">Folder and file names as they will be stored, with '/' as separator.</param>
    /// <param name="knownTags">The tags the user already has; a word that matches one of them comes first.</param>
    /// <param name="exclude">Tags the files carry already.</param>
    public static IReadOnlyList<string> Suggest(
        IEnumerable<string> paths, IEnumerable<string> knownTags, IEnumerable<string>? exclude = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(knownTags);
        var known = knownTags.ToDictionary(t => t, t => t, StringComparer.OrdinalIgnoreCase);
        var excluded = new HashSet<string>(exclude ?? [], StringComparer.OrdinalIgnoreCase);
        var scores = new Dictionary<string, (string Text, double Score)>(StringComparer.OrdinalIgnoreCase);

        void Add(string word, double score)
        {
            var text = known.TryGetValue(word, out var existing) ? existing : Display(word);
            if (text.Length is < 3 or > MaximumTagLength || excluded.Contains(text) || Ignored.Contains(text) || IsNumber(text))
            {
                return;
            }

            // A tag the user has already is worth more: it keeps the vocabulary small.
            var bonus = known.ContainsKey(word) ? 3 : 0;
            scores[text] = scores.TryGetValue(text, out var current)
                ? (current.Text, current.Score + score)
                : (text, score + bonus);
        }

        var list = paths.ToList();
        foreach (var path in list)
        {
            var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < parts.Length; i++)
            {
                var isFile = i == parts.Length - 1;
                var part = isFile ? Path.GetFileNameWithoutExtension(parts[i]) : parts[i];

                // The folder is a good tag as a whole ("Figuren"); the words of file names count less.
                if (!isFile && !part.Contains(' ', StringComparison.Ordinal))
                {
                    Add(part, 2);
                }

                foreach (var word in Words(part))
                {
                    Add(word, isFile ? 1 : 1.5);
                }
            }
        }

        return [.. scores.Values.OrderByDescending(v => v.Score).ThenBy(v => v.Text, StringComparer.OrdinalIgnoreCase)
            .Take(MaximumSuggestions).Select(v => v.Text)];
    }

    private static IEnumerable<string> Words(string text) =>
        Split().Replace(Camel().Replace(text, "$1 $2"), " ")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.ToLower(CultureInfo.InvariantCulture));

    private static string Display(string word) =>
        word.Length == 0 ? word : char.ToUpper(word[0], CultureInfo.InvariantCulture) + word[1..].ToLower(CultureInfo.InvariantCulture);

    private static bool IsNumber(string text) => text.All(c => char.IsDigit(c) || c == '.');

    [GeneratedRegex(@"([a-zäöü])([A-ZÄÖÜ])", RegexOptions.None, 1000)]
    private static partial Regex Camel();

    [GeneratedRegex(@"[^\p{L}\p{N}]+", RegexOptions.None, 1000)]
    private static partial Regex Split();
}
