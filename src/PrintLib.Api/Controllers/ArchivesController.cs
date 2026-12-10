using Microsoft.AspNetCore.Mvc;
using PrintLib.Api.Infrastructure;
using PrintLib.Application.Archives;

namespace PrintLib.Api.Controllers;

[ApiController]
[Route("api/archives")]
public sealed class ArchivesController(ArchiveService archives) : ControllerBase
{
    /// <summary>Takes the archive in and answers at once; unpacking goes on in the background.</summary>
    [HttpPost]
    [UploadLimit(Archive = true)]
    [ProducesResponseType<ArchiveJobSnapshot>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        var job = await archives.StartAsync(content, file.FileName, cancellationToken);
        return AcceptedAtAction(nameof(Job), new { id = job.Id }, job.Snapshot(withEntries: false));
    }

    [HttpGet("jobs/{id:guid}")]
    public ArchiveJobSnapshot Job(Guid id) => archives.Get(id).Snapshot(withEntries: true);
}
