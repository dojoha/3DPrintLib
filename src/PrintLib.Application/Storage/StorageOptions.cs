namespace PrintLib.Application.Storage;

public sealed class StorageOptions
{
    /// <summary>Environment variable LIBRARY_PATH.</summary>
    public string LibraryPath { get; set; } = string.Empty;

    /// <summary>Environment variable THUMBNAIL_PATH.</summary>
    public string ThumbnailPath { get; set; } = string.Empty;

    /// <summary>Environment variable IMPORT_ROOTS, format "name=/path[:rw];name2=/path2".</summary>
    public string ImportRoots { get; set; } = string.Empty;
}
