using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PrintLib.Application.Common;

namespace PrintLib.Api.Infrastructure;

/// <summary>Turns expected failures into ProblemDetails (RFC 9457).</summary>
internal sealed class AppExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    /// <summary>The first failed rule tells the client what to say; the details are the German fallback.</summary>
    private static HttpValidationProblemDetails Validation(ValidationException validation)
    {
        var first = validation.Errors.First();
        IReadOnlyDictionary<string, object?> args = first.CustomState is { } state
            ? ErrorArgs.From(state)
            : first.FormattedMessagePlaceholderValues
                .Where(p => p.Value is string or int or long or decimal)
                .ToDictionary(p => char.ToLowerInvariant(p.Key[0]) + p.Key[1..], p => (object?)p.Value);
        return new HttpValidationProblemDetails(
            validation.Errors.GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()))
        {
            Status = StatusCodes.Status400BadRequest,
            Detail = string.Join(" ", validation.Errors.Select(e => e.ErrorMessage).Distinct()),
            Extensions = { ["code"] = first.ErrorCode, ["field"] = first.PropertyName, ["args"] = args },
        };
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails? details = exception switch
        {
            ValidationException validation => Validation(validation),
            AppException app => new ProblemDetails
            {
                Status = app.Kind switch
                {
                    ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
                    ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
                    ErrorKind.NotFound => StatusCodes.Status404NotFound,
                    ErrorKind.Conflict => StatusCodes.Status409Conflict,
                    _ => StatusCodes.Status400BadRequest,
                },
                Detail = app.Message,
                Extensions = { ["code"] = app.Code, ["args"] = app.Args },
            },
            _ => null,
        };

        if (details is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = details.Status!.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = details });
    }
}
