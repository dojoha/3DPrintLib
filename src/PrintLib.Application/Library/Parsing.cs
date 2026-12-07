using PrintLib.Domain.Library;

namespace PrintLib.Application.Library;

public sealed record ModelInfo(
    long TriangleCount,
    Dimensions? Dimensions,
    Dictionary<string, string> Metadata,
    PrintSettings PrintSettings,
    byte[]? ThumbnailPng);

/// <summary>Reads one file format. New formats are added by registering further implementations.</summary>
public interface IModelFileParser
{
    ModelFormat Format { get; }

    /// <summary>Lower case, including the dot.</summary>
    string Extension { get; }

    /// <param name="content">A seekable stream.</param>
    /// <exception cref="InvalidModelException">The content is not a readable file of this format.</exception>
    Task<ModelInfo> ParseAsync(Stream content, CancellationToken cancellationToken);
}

public sealed class InvalidModelException : Exception
{
    public InvalidModelException(string message)
        : base(message)
    {
    }

    public InvalidModelException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
