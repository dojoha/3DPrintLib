using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Library;

namespace PrintLib.Api.Infrastructure;

/// <summary>Applies MAX_UPLOAD_MB (MAX_ARCHIVE_MB for archives) to an endpoint before the body is read.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class UploadLimitAttribute : Attribute, IResourceFilter
{
    private const long FormOverhead = 1024 * 1024;

    public bool Archive { get; init; }

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var http = context.HttpContext;
        var options = http.RequestServices.GetRequiredService<IOptions<LibraryOptions>>().Value;
        var limit = (Archive ? options.MaximumArchiveBytes : options.MaximumUploadBytes) + FormOverhead;
        if (http.Request.ContentLength > limit)
        {
            throw new AppException(ErrorKind.Invalid, "fileTooLarge", "Die Datei ist größer als erlaubt.");
        }

        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
        {
            size.MaxRequestBodySize = limit;
        }

        http.Features.Set<IFormFeature>(new FormFeature(http.Request, new FormOptions { MultipartBodyLengthLimit = limit }));
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
