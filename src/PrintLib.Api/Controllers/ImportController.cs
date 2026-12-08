using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintLib.Application.Import;
using PrintLib.Domain.Import;
using PrintLib.Domain.Users;

namespace PrintLib.Api.Controllers;

public sealed record ImportRootDto(string Key, bool Writable);

public sealed record ImportSourceDto(
    Guid Id, string RootKey, string Folder, ImportSettings Settings, bool RescanEnabled, DateTime LastRunUtc);

public sealed record RescanRequest(bool Enabled);

public sealed record GrantRootsRequest(IReadOnlyList<string> Roots);

[ApiController]
[Route("api/import")]
public sealed class ImportController(ImportService imports) : ControllerBase
{
    [HttpGet("roots")]
    public async Task<IEnumerable<ImportRootDto>> Roots(CancellationToken cancellationToken) =>
        (await imports.ListRootsAsync(cancellationToken)).Select(r => new ImportRootDto(r.Key, r.IsWritable));

    [HttpGet("roots/{key}/folders")]
    public Task<IReadOnlyList<string>> Folders(string key, [FromQuery] string? path, CancellationToken cancellationToken) =>
        imports.ListFoldersAsync(key, path, cancellationToken);

    [HttpPost("jobs")]
    [ProducesResponseType<ImportJobSnapshot>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Start(StartImportRequest request, CancellationToken cancellationToken)
    {
        var job = await imports.StartAsync(request, cancellationToken);
        return AcceptedAtAction(nameof(Job), new { id = job.Id }, job.Snapshot(withEntries: false));
    }

    [HttpGet("jobs")]
    public IEnumerable<ImportJobSnapshot> Jobs() => imports.ListJobs().Select(j => j.Snapshot(withEntries: false));

    [HttpGet("jobs/{id:guid}")]
    public ImportJobSnapshot Job(Guid id) => imports.GetJob(id).Snapshot(withEntries: true);

    [HttpDelete("jobs/{id:guid}")]
    public IActionResult Cancel(Guid id)
    {
        imports.CancelJob(id);
        return NoContent();
    }

    [HttpGet("sources")]
    public async Task<IEnumerable<ImportSourceDto>> Sources(CancellationToken cancellationToken) =>
        (await imports.ListSourcesAsync(cancellationToken)).Select(s =>
            new ImportSourceDto(s.Id, s.RootKey, s.Folder, s.Settings, s.RescanEnabled, s.LastRunUtc));

    [HttpPut("sources/{id:guid}")]
    public async Task<IActionResult> SetRescan(Guid id, RescanRequest request, CancellationToken cancellationToken)
    {
        await imports.SetRescanAsync(id, request.Enabled, cancellationToken);
        return NoContent();
    }

    [HttpDelete("sources/{id:guid}")]
    public async Task<IActionResult> RemoveSource(Guid id, CancellationToken cancellationToken)
    {
        await imports.RemoveSourceAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("grants/{userId:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public Task<UserImportRoots> Grants(Guid userId, CancellationToken cancellationToken) =>
        imports.GetUserRootsAsync(userId, cancellationToken);

    [HttpPut("grants/{userId:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> SetGrants(Guid userId, GrantRootsRequest request, CancellationToken cancellationToken)
    {
        await imports.SetUserRootsAsync(userId, request.Roots, cancellationToken);
        return NoContent();
    }
}
