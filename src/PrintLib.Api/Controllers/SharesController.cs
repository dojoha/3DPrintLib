using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintLib.Application.Library;

namespace PrintLib.Api.Controllers;

public sealed record CreatedShareDto(ShareInfo Share, string Path);

/// <summary>The links of the owner for one model.</summary>
[ApiController]
[Route("api/files/{fileId:guid}/shares")]
public sealed class FileSharesController(FileShareService shares) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ShareInfo>> List(Guid fileId, CancellationToken cancellationToken) =>
        shares.ListAsync(fileId, cancellationToken);

    /// <summary>The path of the page is returned once; only a hash of the secret is stored.</summary>
    [HttpPost]
    public async Task<CreatedShareDto> Create(Guid fileId, CreateShareRequest request, CancellationToken cancellationToken)
    {
        var created = await shares.CreateAsync(fileId, request, cancellationToken);
        return new CreatedShareDto(created.Share, $"/geteilt/{created.Token}");
    }

    [HttpDelete("{shareId:guid}")]
    public async Task<IActionResult> Revoke(Guid fileId, Guid shareId, CancellationToken cancellationToken)
    {
        await shares.RevokeAsync(fileId, shareId, cancellationToken);
        return NoContent();
    }
}

/// <summary>Reading a shared model without an account. The secret in the address is the only credential.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/public/{token}")]
public sealed class PublicSharesController(FileShareService shares) : ControllerBase
{
    [HttpGet]
    public async Task<SharedModel> View(string token, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return await shares.ViewAsync(token, cancellationToken);
    }

    [HttpGet("content")]
    public async Task<IActionResult> Download(string token, CancellationToken cancellationToken)
    {
        var (content, fileName) = await shares.OpenContentAsync(token, cancellationToken);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(content, "application/octet-stream", fileName);
    }

    [HttpGet("thumbnail")]
    public async Task<IActionResult> Thumbnail(string token, CancellationToken cancellationToken)
    {
        if (await shares.OpenThumbnailAsync(token, cancellationToken) is not { } content)
        {
            return NotFound();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(content, "image/png");
    }
}
