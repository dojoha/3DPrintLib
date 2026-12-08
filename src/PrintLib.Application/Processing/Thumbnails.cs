using PrintLib.Domain.Library;

namespace PrintLib.Application.Processing;

/// <summary>Draws the preview image of a model.</summary>
public interface IThumbnailRenderer
{
    /// <param name="content">A seekable stream.</param>
    /// <returns>A PNG.</returns>
    /// <exception cref="Library.InvalidModelException">There is nothing that can be drawn.</exception>
    byte[] Render(Stream content, ModelFormat format, CancellationToken cancellationToken);
}

public sealed record PendingThumbnail(
    Guid Id, string RootKey, string RelativePath, ModelFormat Format, long SizeBytes, DateTime CreatedAtUtc);

/// <summary>The files that still have no preview image.</summary>
public interface IThumbnailBacklog
{
    /// <summary>Oldest first, only files added after the given time.</summary>
    Task<IReadOnlyList<PendingThumbnail>> NextAsync(
        DateTime after, long maximumBytes, int count, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid ownerId, long maximumBytes, CancellationToken cancellationToken);

    /// <returns>False if the file is gone or got an image in the meantime.</returns>
    Task<bool> CompleteAsync(Guid id, string version, CancellationToken cancellationToken);

    /// <summary>The content cannot be drawn; it is not tried again.</summary>
    Task FailAsync(Guid id, CancellationToken cancellationToken);
}
