using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Net.Http.Headers;
using PrintLib.Api.Infrastructure;
using PrintLib.Application.Library;

namespace PrintLib.Api.Controllers;

[ApiController]
[Route("api/files")]
public sealed class FilesController(LibraryService library, IFileStorage storage, IMemoryCache cache) : ControllerBase
{
    private static readonly TimeSpan ArchiveLifetime = TimeSpan.FromMinutes(15);

    /// <summary>Prepares a ZIP of several files. The browser cannot send its token with a plain download, so the
    /// result is a short-lived, unguessable address.</summary>
    /// <summary>Gives several files a category and/or more tags.</summary>
    [HttpPost("assign")]
    public async Task<AssignedDto> Assign(AssignRequest request, CancellationToken cancellationToken) =>
        new(await library.AssignAsync(request, cancellationToken));

    [HttpPost("archive")]
    public async Task<ArchiveDto> PrepareArchive(ArchiveRequest request, CancellationToken cancellationToken)
    {
        var entries = await library.PrepareArchiveAsync(request.Ids, cancellationToken);
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        cache.Set($"archive:{token}", entries, ArchiveLifetime);
        return new ArchiveDto($"/api/files/archive/{token}/bibliothek.zip", entries.Count);
    }

    [HttpGet("archive/{token}/{fileName}")]
    [AllowAnonymous]
    public async Task Archive(string token, string fileName, CancellationToken cancellationToken)
    {
        if (!cache.TryGetValue($"archive:{token}", out IReadOnlyList<ArchiveEntry>? entries) || entries is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        // The ZIP library writes headers and the directory synchronously, in small pieces.
        HttpContext.Features.Get<IHttpBodyControlFeature>()?.AllowSynchronousIO = true;
        Response.ContentType = "application/zip";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = "bibliothek.zip" }.ToString();
        await PrintLib.Application.Library.Archive.WriteAsync(Response.Body, entries, storage, cancellationToken);
    }

    [HttpGet]
    public async Task<FileListDto> Search([FromQuery] FileQuery query, CancellationToken cancellationToken)
    {
        var page = await library.SearchAsync(query, cancellationToken);
        return new FileListDto([.. page.Items.Select(FileDto.From)], page.Total);
    }

    /// <summary>One file per request. 409 lists existing files with the same content.</summary>
    [HttpPost]
    [UploadLimit]
    [ProducesResponseType<UploadResultDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<UploadResultDto>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Upload(
        IFormFile file, [FromForm] string? folder, [FromForm] bool allowDuplicate, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        var result = await library.UploadAsync(content, file.FileName, folder, allowDuplicate, cancellationToken);
        var body = new UploadResultDto(
            result.File is null ? null : FileDto.From(result.File),
            [.. result.Duplicates.Select(d => new DuplicateDto(d.Id, d.Name, LibraryService.DisplayPath(d)))]);
        return StatusCode(result.File is null ? StatusCodes.Status409Conflict : StatusCodes.Status201Created, body);
    }

    [HttpGet("{id:guid}")]
    public async Task<FileDetailDto> Get(Guid id, CancellationToken cancellationToken) =>
        FileDetailDto.From(await library.GetAsync(id, cancellationToken));

    [HttpPut("{id:guid}")]
    public async Task<FileDetailDto> Update(Guid id, UpdateFileRequest request, CancellationToken cancellationToken) =>
        FileDetailDto.From(await library.UpdateAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/move")]
    public async Task<FileDetailDto> Move(Guid id, MoveFileRequest request, CancellationToken cancellationToken) =>
        FileDetailDto.From(await library.MoveAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] bool deleteFile, CancellationToken cancellationToken)
    {
        await library.DeleteAsync(id, deleteFile, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var (content, fileName) = await library.OpenContentAsync(id, cancellationToken);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-cache";
        return File(content, "application/octet-stream", fileName);
    }

    [HttpGet("{id:guid}/thumbnail")]
    public async Task<IActionResult> Thumbnail(Guid id, [FromQuery] string? v, CancellationToken cancellationToken)
    {
        if (await library.OpenThumbnailAsync(id, cancellationToken) is not var (content, version))
        {
            return NotFound();
        }

        // The version is part of the address, so a matching response never changes.
        Response.Headers.CacheControl = v == version ? "private, max-age=31536000, immutable" : "private, no-cache";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, "image/png", null, new EntityTagHeaderValue($"\"{version}\""));
    }

    [HttpPut("{id:guid}/thumbnail")]
    [Consumes("image/png")]
    [RequestSizeLimit(LibraryService.MaximumThumbnailBytes)]
    public async Task<ThumbnailDto> SetThumbnail(Guid id, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        return new ThumbnailDto(await library.SetThumbnailAsync(id, buffer.ToArray(), cancellationToken));
    }
}
