namespace PrintLib.Application.Processing;

/// <summary>How much of the machine the background workers use. 0 means: derived from the machine.</summary>
public sealed class ProcessingOptions
{
    /// <summary>Cores available to the process; limits of the container are respected.</summary>
    public int Cores { get; set; } = Environment.ProcessorCount;

    /// <summary>Memory available to the process, or of the machine without a limit.</summary>
    public long TotalMemoryBytes { get; set; } = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;

    /// <summary>Environment variable WORKER_MEMORY_PERCENT. The rest stays for database and system.</summary>
    public int MemoryPercent { get; set; } = 70;

    /// <summary>Environment variable IMPORT_PARALLELISM.</summary>
    public int ImportParallelism { get; set; }

    /// <summary>Environment variable THUMBNAIL_PARALLELISM.</summary>
    public int ThumbnailParallelism { get; set; }

    /// <summary>Environment variable THUMBNAIL_MAX_MB. Larger files get no preview image.</summary>
    public int ThumbnailMaximumMegabytes { get; set; } = 256;

    public long MemoryBudgetBytes => TotalMemoryBytes / 100 * MemoryPercent;

    public long ThumbnailMaximumBytes => ThumbnailMaximumMegabytes * 1024L * 1024L;

    /// <summary>Reading from a drive mostly waits, so there are more readers than cores.</summary>
    public int ImportWorkers => ImportParallelism > 0 ? ImportParallelism : Math.Clamp(Cores * 4, 8, 32);

    /// <summary>Drawing needs the processor; two more keep it busy while others read.</summary>
    public int ThumbnailWorkers => ThumbnailParallelism > 0 ? ThumbnailParallelism : Cores + 2;
}
