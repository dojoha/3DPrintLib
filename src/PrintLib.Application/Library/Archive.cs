using System.IO.Compression;
using System.Text;

namespace PrintLib.Application.Library;

/// <summary>A file that goes into a download archive.</summary>
public sealed record ArchiveEntry(string RootKey, string Path, string Name);

/// <summary>Packs several library files into one ZIP stream.</summary>
public static class Archive
{
    public const int MaximumFiles = 1000;

    /// <summary>Gives equal names a number ("a.stl", "a (2).stl"), so that nothing is overwritten.</summary>
    public static IReadOnlyList<string> UniqueNames(IEnumerable<string> names)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var name in names)
        {
            var candidate = name;
            var dot = name.LastIndexOf('.');
            var (stem, extension) = dot > 0 ? (name[..dot], name[dot..]) : (name, string.Empty);
            for (var number = 2; !used.Add(candidate); number++)
            {
                candidate = $"{stem} ({number}){extension}";
            }

            result.Add(candidate);
        }

        return result;
    }

    /// <summary>Writes the files one after another, so that memory use does not depend on their size.</summary>
    public static async Task WriteAsync(
        Stream output, IReadOnlyList<ArchiveEntry> entries, IFileStorage storage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(storage);
        var missing = new List<string>();
        var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        await using (archive.ConfigureAwait(false))
        {
            foreach (var entry in entries)
            {
                var source = storage.OpenRead(entry.RootKey, entry.Path);
                if (source is null)
                {
                    missing.Add(entry.Name);
                    continue;
                }

                await using (source.ConfigureAwait(false))
                {
                    var zipped = archive.CreateEntry(entry.Name, CompressionLevel.Fastest);
                    var target = await zipped.OpenAsync(cancellationToken).ConfigureAwait(false);
                    await using (target.ConfigureAwait(false))
                    {
                        await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            if (missing.Count > 0)
            {
                var note = archive.CreateEntry("FEHLENDE-DATEIEN.txt");
                var target = await note.OpenAsync(cancellationToken).ConfigureAwait(false);
                await using (target.ConfigureAwait(false))
                {
                    var text = "Diese Dateien waren nicht mehr vorhanden:\r\n" + string.Join("\r\n", missing);
                    await target.WriteAsync(Encoding.UTF8.GetBytes(text), cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }
}
