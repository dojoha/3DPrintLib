using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Net.Http.Headers;
using PrintLib.Api.Infrastructure;
using PrintLib.Application.Library;
using PrintLib.Application.Projects;

namespace PrintLib.Api.Controllers;

[ApiController]
[Route("api/projects")]
public sealed class ProjectsController(ProjectService projects, IMemoryCache cache) : ControllerBase
{
    private static readonly TimeSpan ArchiveLifetime = TimeSpan.FromMinutes(15);

    [HttpGet]
    public async Task<IEnumerable<ProjectDto>> List(CancellationToken cancellationToken) =>
        (await projects.ListAsync(cancellationToken)).Select(s => ProjectDto.From(s.Project, s.Files, s.Trashed));

    /// <summary>The projects with their folders, for the tree.</summary>
    [HttpGet("tree")]
    public Task<IReadOnlyList<ProjectTree>> Tree(CancellationToken cancellationToken) => projects.TreeAsync(cancellationToken);

    [HttpPost]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateProjectRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, ProjectDto.From(await projects.CreateAsync(request, cancellationToken)));

    [HttpGet("{id:guid}")]
    public async Task<ProjectDto> Get(Guid id, CancellationToken cancellationToken) =>
        ProjectDto.From(await projects.GetAsync(id, cancellationToken));

    [HttpPut("{id:guid}")]
    public async Task<ProjectDto> Update(Guid id, UpdateProjectRequest request, CancellationToken cancellationToken) =>
        ProjectDto.From(await projects.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await projects.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>The contents of one folder: its subfolders and files.</summary>
    [HttpGet("{id:guid}/folder")]
    public async Task<FolderListingDto> Folder(Guid id, [FromQuery] string? path, CancellationToken cancellationToken)
    {
        var listing = await projects.ListFolderAsync(id, path, cancellationToken);
        return new FolderListingDto(listing.Folder, listing.Folders, [.. listing.Files.Select(ProjectFileDto.From)]);
    }

    [HttpPost("{id:guid}/folders")]
    public async Task<IActionResult> CreateFolder(Guid id, FolderRequest request, CancellationToken cancellationToken)
    {
        await projects.CreateFolderAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:guid}/folders")]
    public async Task<IActionResult> MoveFolder(Guid id, MoveFolderRequest request, CancellationToken cancellationToken)
    {
        await projects.MoveFolderAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/folders")]
    public async Task<RemovedDto> DeleteFolder(Guid id, [FromQuery] string path, CancellationToken cancellationToken) =>
        new(await projects.DeleteFolderAsync(id, path, cancellationToken));

    /// <summary>One file per request, of any type.</summary>
    [HttpPost("{id:guid}/files")]
    [UploadLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = long.MaxValue)]
    public async Task<IActionResult> Upload(
        Guid id, IFormFile file, [FromForm] string? folder, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        var result = await projects.UploadAsync(id, content, file.FileName, folder, cancellationToken);
        return StatusCode(
            StatusCodes.Status201Created,
            new UploadedProjectFileDto(
                ProjectFileDto.From(result.File), result.Model is null ? null : FileDto.From(result.Model), result.Warning));
    }

    /// <summary>Takes models of the library into the project.</summary>
    [HttpPost("{id:guid}/library-files")]
    public Task<AddedFromLibrary> AddFromLibrary(Guid id, AddLibraryFilesRequest request, CancellationToken cancellationToken) =>
        projects.AddLibraryFilesAsync(id, request, cancellationToken);

    [HttpPut("{id:guid}/files/{fileId:guid}")]
    public async Task<IActionResult> MoveFile(
        Guid id, Guid fileId, MoveProjectFileRequest request, CancellationToken cancellationToken)
    {
        await projects.MoveFileAsync(id, fileId, request, cancellationToken);
        return NoContent();
    }

    /// <summary>Moves the file to the trash.</summary>
    [HttpDelete("{id:guid}/files/{fileId:guid}")]
    public async Task<IActionResult> Trash(Guid id, Guid fileId, CancellationToken cancellationToken)
    {
        await projects.TrashFileAsync(id, fileId, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/files/{fileId:guid}/content")]
    public async Task<IActionResult> Download(Guid id, Guid fileId, CancellationToken cancellationToken)
    {
        var (content, fileName) = await projects.OpenContentAsync(id, fileId, cancellationToken);
        // Files of any type: never shown by the browser, always saved.
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-cache";
        return File(content, "application/octet-stream", fileName);
    }

    [HttpGet("{id:guid}/trash")]
    public async Task<IEnumerable<ProjectFileDto>> ListTrash(Guid id, CancellationToken cancellationToken) =>
        (await projects.ListTrashAsync(id, cancellationToken)).Select(ProjectFileDto.From);

    [HttpPost("{id:guid}/trash/{fileId:guid}/restore")]
    public async Task<IActionResult> Restore(Guid id, Guid fileId, CancellationToken cancellationToken)
    {
        await projects.RestoreFileAsync(id, fileId, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/trash/{fileId:guid}")]
    public async Task<IActionResult> Purge(Guid id, Guid fileId, CancellationToken cancellationToken)
    {
        await projects.PurgeFileAsync(id, fileId, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/trash")]
    public async Task<RemovedDto> EmptyTrash(Guid id, CancellationToken cancellationToken) =>
        new(await projects.EmptyTrashAsync(id, cancellationToken));

    /// <summary>Prepares a ZIP with the folder structure; the address works like the one of the library.</summary>
    [HttpPost("{id:guid}/archive")]
    public async Task<ArchiveDto> PrepareArchive(Guid id, ProjectArchiveRequest request, CancellationToken cancellationToken)
    {
        var entries = await projects.PrepareArchiveAsync(id, request, cancellationToken);
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        cache.Set($"archive:{token}", entries, ArchiveLifetime);
        return new ArchiveDto($"/api/files/archive/{token}/projekt.zip", entries.Count);
    }

    [HttpGet("{id:guid}/cover")]
    public async Task<IActionResult> Cover(Guid id, [FromQuery] string? v, CancellationToken cancellationToken)
    {
        if (await projects.OpenCoverAsync(id, cancellationToken) is not var (content, contentType, version))
        {
            return NotFound();
        }

        Response.Headers.CacheControl = v == version ? "private, max-age=31536000, immutable" : "private, no-cache";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, contentType, null, new EntityTagHeaderValue($"\"{version}\""));
    }
}
