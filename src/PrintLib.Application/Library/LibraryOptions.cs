namespace PrintLib.Application.Library;

public sealed class LibraryOptions
{
    /// <summary>Environment variable MAX_UPLOAD_MB.</summary>
    public int MaximumUploadMegabytes { get; set; } = 500;

    /// <summary>Environment variable PREVIEW_WARN_MB. Larger files are only shown in 3D on request.</summary>
    public int PreviewWarningMegabytes { get; set; } = 50;

    /// <summary>Environment variable IMPORT_PARALLELISM: files read at the same time during an import.</summary>
    public int ImportParallelism { get; set; } = 4;

    public long MaximumUploadBytes => MaximumUploadMegabytes * 1024L * 1024L;
}
