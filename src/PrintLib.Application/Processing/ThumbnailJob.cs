using Microsoft.Extensions.Logging;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;

namespace PrintLib.Application.Processing;

/// <summary>Creates the preview image of one file, entirely in memory.</summary>
public sealed partial class ThumbnailJob(
    IThumbnailBacklog backlog,
    IFileStorage storage,
    IThumbnailStore thumbnails,
    IThumbnailRenderer renderer,
    MemoryBudget memory,
    ILogger<ThumbnailJob> logger)
{
    private const long FixedBytes = 16 * 1024 * 1024;

    public async Task RunAsync(PendingThumbnail file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        try
        {
            // A 3MF is compressed; its meshes need a multiple of the file size.
            var factor = file.Format == ModelFormat.ThreeMf ? 10 : 1;
            using var reserved = await memory.ReserveAsync((file.SizeBytes * factor) + FixedBytes, cancellationToken);

            using var content = new MemoryStream();
            await using (var source = storage.OpenRead(file.RootKey, file.RelativePath))
            {
                if (source is null)
                {
                    return;
                }

                content.Capacity = (int)Math.Min(source.Length, int.MaxValue / 2);
                await source.CopyToAsync(content, cancellationToken);
            }

            content.Position = 0;
            var png = renderer.Render(content, file.Format, cancellationToken);
            await thumbnails.SaveAsync(file.Id, png, cancellationToken);
            await backlog.CompleteAsync(file.Id, Guid.NewGuid().ToString("N"), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (InvalidModelException exception)
        {
            LogNotDrawable(file.RelativePath, exception.Message);
            await backlog.FailAsync(file.Id, cancellationToken);
        }
#pragma warning disable CA1031 // One file must not stop the others; it is tried again in the next round.
        catch (Exception exception)
        {
            LogFailed(exception, file.RelativePath);
        }
#pragma warning restore CA1031
    }

    [LoggerMessage(LogLevel.Warning, "No preview image for {Path}: {Reason}")]
    private partial void LogNotDrawable(string path, string reason);

    [LoggerMessage(LogLevel.Warning, "Preview image failed for {Path}")]
    private partial void LogFailed(Exception exception, string path);
}
