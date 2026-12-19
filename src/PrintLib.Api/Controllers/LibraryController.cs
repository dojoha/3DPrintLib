using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PrintLib.Application.Library;

namespace PrintLib.Api.Controllers;

public sealed record TagSuggestionRequest(IReadOnlyList<string>? Paths, IReadOnlyList<string>? Exclude);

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

    /// <summary>Tags for files that are about to be added, taken from their folder and file names.</summary>
    [HttpPost("tag-suggestions")]
    public async Task<IReadOnlyList<string>> SuggestTags(TagSuggestionRequest request, CancellationToken cancellationToken) =>
        TagSuggester.Suggest(
            (request.Paths ?? []).Take(2000).Select(p => p.Length > 600 ? p[..600] : p),
            await library.ListTagsAsync(cancellationToken),
            request.Exclude);

    [HttpGet("groups")]
    public async Task<FileGroupsDto> Groups(CancellationToken cancellationToken)
    {
        var groups = await library.ListGroupsAsync(cancellationToken);
        return new FileGroupsDto(
            groups.Categories.Select(c => new CategoryGroupDto(c.Id, c.Name, c.Files)),
            groups.WithoutCategory,
            groups.Tags.Select(t => new TagDto(t.Name, t.Files)),
            groups.WithoutTags);
    }

    [HttpGet("tags/usage")]
    public async Task<IEnumerable<TagDto>> TagUsage(CancellationToken cancellationToken) =>
        (await library.ListTagUsageAsync(cancellationToken)).Select(t => new TagDto(t.Name, t.Files));

    [HttpPut("tags")]
    public async Task<IActionResult> RenameTag(RenameTagRequest request, CancellationToken cancellationToken)
    {
        await library.RenameTagAsync(request.Name, request.NewName, cancellationToken);
        return NoContent();
    }

    [HttpDelete("tags")]
    public async Task<IActionResult> DeleteTag([FromQuery] string name, CancellationToken cancellationToken)
    {
        await library.DeleteTagAsync(name, cancellationToken);
        return NoContent();
    }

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
