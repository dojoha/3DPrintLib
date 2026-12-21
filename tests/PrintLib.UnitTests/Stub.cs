using System.Reflection;

namespace PrintLib.UnitTests;

/// <summary>An implementation of an interface whose members answer from handlers; what is not set throws.</summary>
public class Stub : DispatchProxy
{
    /// <summary>Key: method name, for overloads followed by ":" and the type of the first parameter.</summary>
    public Dictionary<string, Func<object?[], object?>> Handlers { get; } = [];

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        var parameters = targetMethod.GetParameters();
        var keys = new[] { $"{targetMethod.Name}:{(parameters.Length > 0 ? parameters[0].ParameterType.Name : string.Empty)}", targetMethod.Name };
        foreach (var key in keys)
        {
            if (Handlers.TryGetValue(key, out var handler))
            {
                return handler(args ?? []);
            }
        }

        throw new NotSupportedException(targetMethod.Name);
    }

    public static (T Instance, Stub Handlers) Of<T>()
        where T : class
    {
        var instance = Create<T, Stub>();
        return (instance, (Stub)(object)instance);
    }
}
