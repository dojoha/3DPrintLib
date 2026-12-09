using System.Reflection;

namespace PrintLib.Application.Common;

public enum ErrorKind
{
    Invalid,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
}

/// <summary>A failure reason that the client translates: a code of the language files and its values.</summary>
public sealed record Localized(string Code, IReadOnlyDictionary<string, object?> Args);

public static class ErrorArgs
{
    private static readonly IReadOnlyDictionary<string, object?> None = new Dictionary<string, object?>();

    /// <summary>Takes the properties of an anonymous object as named values.</summary>
    public static IReadOnlyDictionary<string, object?> From(object? args) =>
        args is null
            ? None
            : args as IReadOnlyDictionary<string, object?> ?? args.GetType()
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .ToDictionary(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..], p => p.GetValue(args));
}

/// <summary>
/// An expected failure. The code and values are translated by the client;
/// the message (German) is the fallback and what appears in logs.
/// </summary>
public sealed class AppException : Exception
{
    public AppException(ErrorKind kind, string code, string message, object? args = null)
        : base(message)
    {
        Kind = kind;
        Code = code;
        Args = ErrorArgs.From(args);
    }

    public ErrorKind Kind { get; }

    public string Code { get; }

    public IReadOnlyDictionary<string, object?> Args { get; }
}
