using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PrintLib.Application.Library;

namespace PrintLib.Api.Controllers;

[ApiController]
[Route("api/library")]
public sealed class LibraryController(LibraryService library, IOptions<LibraryOptions> options) : ControllerBase
{
    [HttpGet("config")]
    public LibraryConfigDto Config() => new(options.Value.MaximumUploadMegabytes, options.Value.PreviewWarningMegabytes);

    [HttpGet("folders")]
    public Task<IReadOnlyList<string>> Folders([FromQuery] string? root, CancellationToken cancellationToken) =>
        library.ListFoldersAsync(root, cancellationToken);

    [HttpGet("tree")]
    public Task<IReadOnlyList<FolderSource>> Tree(CancellationToken cancellationToken) =>
        library.ListTreeAsync(cancellationToken);

    [HttpGet("tags")]
    public Task<IReadOnlyList<string>> Tags(CancellationToken cancellationToken) => library.ListTagsAsync(cancellationToken);

    [HttpGet("categories")]
    public async Task<IEnumerable<CategoryDto>> Categories(CancellationToken cancellationToken) =>
        (await library.ListCategoriesAsync(cancellationToken)).Select(c => new CategoryDto(c.Id, c.Name));

    [HttpPost("categories")]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateCategory(CategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await library.CreateCategoryAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new CategoryDto(category.Id, category.Name));
    }

    [HttpDelete("categories/{id:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken cancellationToken)
    {
        await library.DeleteCategoryAsync(id, cancellationToken);
        return NoContent();
    }
}
