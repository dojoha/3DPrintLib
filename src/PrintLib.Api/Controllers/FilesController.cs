using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Net.Http.Headers;
using PrintLib.Api.Infrastructure;
using PrintLib.Application.Library;
using PrintLib.Application.Printing;
using PrintLib.Application.Projects;
using PrintLib.Domain.Library;

namespace PrintLib.Api.Controllers;

[ApiController]
[Route("api/files")]
public sealed class FilesController(
    LibraryService library,
    ProjectService projects,
    PrintHistoryService history,
    FilePhotoService photos,
    IFileStorage storage,
    IMemoryCache cache) : ControllerBase
{
    private static readonly TimeSpan ArchiveLifetime = TimeSpan.FromMinutes(15);
    private static readonly System.Text.RegularExpressions.Regex ArchiveName = new(@"^[A-Za-z0-9_-]{1,40}.zip$", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1));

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
        Response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = ArchiveName.IsMatch(fileName) ? fileName : "bibliothek.zip" }.ToString();
        await PrintLib.Application.Library.Archive.WriteAsync(Response.Body, entries, storage, cancellationToken);
    }

    /// <summary>Address with which the slicer fetches a model. The slicer cannot sign in, so the address is
    /// short-lived and unguessable, like the one of a ZIP.</summary>
    [HttpPost("{id:guid}/slicer-link")]
    public async Task<SlicerLinkDto> SlicerLink(Guid id, CancellationToken cancellationToken)
    {
        var entry = await library.PrepareSlicerOpenAsync(id, cancellationToken);
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        cache.Set($"slicer:{token}", entry, ArchiveLifetime);
        return new SlicerLinkDto($"/api/files/slicer/{token}/{Uri.EscapeDataString(entry.Name)}");
    }

    [HttpGet("slicer/{token}/{fileName}")]
    [AllowAnonymous]
    public IActionResult SlicerDownload(string token, string fileName)
    {
        if (!cache.TryGetValue($"slicer:{token}", out ArchiveEntry? entry) || entry is null)
        {
            return NotFound();
        }

        var content = storage.OpenRead(entry.RootKey, entry.Path);
        if (content is null)
        {
            return NotFound();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        var type = entry.Name.EndsWith(".stl", StringComparison.OrdinalIgnoreCase) ? "model/stl"
            : entry.Name.EndsWith(".scad", StringComparison.OrdinalIgnoreCase) ? "application/x-openscad"
            : "model/3mf";
        return File(content, type, entry.Name);
    }

    [HttpGet]
    public async Task<FileListDto> Search([FromQuery] FileQuery query, CancellationToken cancellationToken)
    {
        var page = await library.SearchAsync(query, cancellationToken);
        // Models of projects show the project instead of a path.
        var names = page.Items.Any(f => f.ProjectId is not null)
            ? (await projects.ListAsync(cancellationToken)).ToDictionary(p => p.Project.Id, p => p.Project.Name)
            : [];
        var ids = page.Items.Select(f => f.Id).ToList();
        var summaries = await history.SummariesAsync(ids, cancellationToken);
        var photoCounts = await photos.CountsAsync(ids, cancellationToken);
        return new FileListDto(
            [.. page.Items.Select(f =>
            {
                var dto = f.ProjectId is { } id && names.TryGetValue(id, out var name)
                    ? FileDto.From(f) with { Path = $"Projekt: {name}" }
                    : FileDto.From(f);
                return dto.With(summaries.GetValueOrDefault(f.Id), photoCounts.GetValueOrDefault(f.Id));
            })],
            page.Total);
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
        await DetailAsync(await library.GetAsync(id, cancellationToken), cancellationToken);

    [HttpPut("{id:guid}")]
    public async Task<FileDetailDto> Update(Guid id, UpdateFileRequest request, CancellationToken cancellationToken) =>
        await DetailAsync(await library.UpdateAsync(id, request, cancellationToken), cancellationToken);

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

    [HttpGet("{id:guid}/versions")]
    public async Task<IEnumerable<FileDto>> Versions(Guid id, CancellationToken cancellationToken) =>
        (await library.ListVersionsAsync(id, cancellationToken)).Select(FileDto.From);

    [HttpPost("versions")]
    public async Task<IEnumerable<FileDto>> GroupVersions(GroupVersionsRequest request, CancellationToken cancellationToken) =>
        (await library.GroupVersionsAsync(request, cancellationToken)).Select(FileDto.From);

    [HttpPut("{id:guid}/version")]
    public async Task<FileDto> SetVersionLabel(Guid id, VersionLabelRequest request, CancellationToken cancellationToken) =>
        FileDto.From(await library.SetVersionLabelAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}/version")]
    public async Task<IActionResult> LeaveVersions(Guid id, CancellationToken cancellationToken)
    {
        await library.LeaveVersionGroupAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Files of the same folder with the same name, such as the G-code of a model.</summary>
    [HttpGet("{id:guid}/related")]
    public async Task<IEnumerable<FileDto>> Related(Guid id, CancellationToken cancellationToken) =>
        (await library.ListRelatedAsync(id, cancellationToken)).Select(FileDto.From);

    /// <summary>Stage, favourite and the list of things to print.</summary>
    [HttpPut("{id:guid}/marks")]
    public async Task<FileDetailDto> SetMarks(Guid id, MarksRequest request, CancellationToken cancellationToken) =>
        await DetailAsync(await library.SetMarksAsync(id, request, cancellationToken), cancellationToken);

    [HttpGet("{id:guid}/prints")]
    public async Task<IEnumerable<PrintEntryDto>> Prints(Guid id, CancellationToken cancellationToken) =>
        (await history.ListAsync(id, cancellationToken)).Select(PrintEntryDto.From);

    /// <summary>A print of the model, entered by hand.</summary>
    [HttpPost("{id:guid}/prints")]
    public async Task<PrintEntryDto> LogPrint(Guid id, LogPrintDto request, CancellationToken cancellationToken) =>
        PrintEntryDto.From(await history.LogAsync(id, new LogPrintRequest(request.Succeeded, request.Note, request.Date, request.Copies, request.WastePercent, request.Lines), cancellationToken));

    /// <summary>The filaments of a G-code file with a suggested spool each, to be taken over when booking a print.</summary>
    [HttpGet("{id:guid}/gcode-usage")]
    public async Task<GcodeUsageDto> GcodeUsage(Guid id, CancellationToken cancellationToken)
    {
        var (content, fileName) = await library.OpenContentAsync(id, cancellationToken);
        await using var stream = content;
        PrintLib.Application.Gcode.GcodeUsageReport report;
        try
        {
            report = PrintLib.Application.Gcode.GcodeUsageReader.Read(stream, fileName);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            throw new PrintLib.Application.Common.AppException(
                PrintLib.Application.Common.ErrorKind.Invalid, "noGcode", "Die Datei enthält keinen G-Code mit Verbrauchsangaben.");
        }

        var lines = report.Filaments.Select(f => new UsageLineRequest(
            f.Slot, f.Type, f.ColorHex, null, Math.Round(f.BestGrams ?? 0, 2), Math.Round(f.Millimetres, 2), 0, f.FooterCost, f.Deviates)).ToList();
        return new GcodeUsageDto(await history.SuggestSpoolsAsync(lines, cancellationToken), report.PrintSeconds, report.Layers, report.HasFooter);
    }

    [HttpDelete("prints/{printId:guid}")]
    public async Task<IActionResult> DeletePrint(Guid printId, CancellationToken cancellationToken)
    {
        await history.DeleteAsync(printId, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/photos")]
    public async Task<IEnumerable<FilePhotoDto>> Photos(Guid id, CancellationToken cancellationToken) =>
        (await photos.ListAsync(id, cancellationToken)).Select(p => new FilePhotoDto(p.Id, p.CreatedAtUtc));

    [HttpPost("{id:guid}/photos")]
    [Consumes("image/jpeg")]
    [RequestSizeLimit(FilePhotoService.MaximumBytes)]
    public async Task<FilePhotoDto> AddPhoto(Guid id, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        var photo = await photos.AddAsync(id, buffer.ToArray(), cancellationToken);
        return new FilePhotoDto(photo.Id, photo.CreatedAtUtc);
    }

    [HttpGet("{id:guid}/photos/{photoId:guid}")]
    public async Task<IActionResult> Photo(Guid id, Guid photoId, CancellationToken cancellationToken)
    {
        var jpeg = await photos.GetAsync(id, photoId, cancellationToken);
        Response.Headers.XContentTypeOptions = "nosniff";

        // A photo never changes under its address.
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(jpeg, "image/jpeg");
    }

    [HttpDelete("{id:guid}/photos/{photoId:guid}")]
    public async Task<IActionResult> DeletePhoto(Guid id, Guid photoId, CancellationToken cancellationToken)
    {
        await photos.DeleteAsync(id, photoId, cancellationToken);
        return NoContent();
    }

    private async Task<FileDetailDto> DetailAsync(LibraryFile file, CancellationToken cancellationToken)
    {
        var detail = FileDetailDto.From(file);
        var summaries = await history.SummariesAsync([file.Id], cancellationToken);
        detail = detail with { File = detail.File.With(summaries.GetValueOrDefault(file.Id), 0) };
        return await projects.DescribeModelAsync(file, cancellationToken) is var (projectId, name, folder, fileName)
            ? detail with { Project = new ModelProjectDto(projectId, name, folder, fileName) }
            : detail;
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
