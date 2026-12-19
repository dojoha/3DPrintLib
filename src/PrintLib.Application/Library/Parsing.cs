using PrintLib.Application.Common;
using PrintLib.Domain.Library;

namespace PrintLib.Application.Library;

public sealed record ModelInfo(
    long TriangleCount,
    Dimensions? Dimensions,
    Dictionary<string, string> Metadata,
    PrintSettings PrintSettings,
    byte[]? ThumbnailPng,
    int? PrintSeconds = null);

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
    private readonly object? _args;

    public InvalidModelException(string code, string message, object? args = null, Exception? inner = null)
        : base(message, inner)
    {
        Code = code;
        _args = args;
    }

    public string Code { get; }

    /// <summary>What the client translates; the message is the German fallback.</summary>
    public Localized Reason => new(Code, ErrorArgs.From(_args));
}
