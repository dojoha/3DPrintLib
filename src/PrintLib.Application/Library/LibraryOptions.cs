namespace PrintLib.Application.Library;

public sealed class LibraryOptions
{
    /// <summary>Environment variable MAX_UPLOAD_MB.</summary>
    public int MaximumUploadMegabytes { get; set; } = 500;

    /// <summary>Environment variable PREVIEW_WARN_MB. Larger files are only shown in 3D on request.</summary>
    public int PreviewWarningMegabytes { get; set; } = 50;

    /// <summary>Environment variable MAX_ARCHIVE_MB. Largest archive (zip, rar, 7z) that is accepted.</summary>
    public int MaximumArchiveMegabytes { get; set; } = 2048;

    public long MaximumArchiveBytes => MaximumArchiveMegabytes * 1024L * 1024L;

    public long MaximumUploadBytes => MaximumUploadMegabytes * 1024L * 1024L;
}
