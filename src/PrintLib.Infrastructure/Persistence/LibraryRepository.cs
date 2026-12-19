using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;
using PrintLib.Domain.Printing;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class LibraryRepository(AppDbContext db) : ILibraryRepository
{
    public async Task<Page<LibraryFile>> SearchAsync(
        Guid ownerId, FileQuery query, string? folderPrefix, CancellationToken cancellationToken)
    {
        var files = Filter(ownerId, query, folderPrefix);
        var total = await files.CountAsync(cancellationToken);
        var items = await files
            .OrderBy(f => f.Name).ThenBy(f => f.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Include(f => f.Tags)
            .Include(f => f.Category)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        return new Page<LibraryFile>(items, total);
    }

    /// <summary>All the conditions of a search; separate, so that a test can look at the SQL.</summary>
    internal IQueryable<LibraryFile> Filter(Guid ownerId, FileQuery query, string? folderPrefix)
    {
        var files = db.Files.AsNoTracking().Where(f => f.OwnerId == ownerId);

        // Every word has to occur somewhere. The columns use a case insensitive collation.
        foreach (var word in (query.Search ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(8))
        {
            files = files.Where(f => f.Name.Contains(word)
                || f.Description.Contains(word)
                || f.Notes.Contains(word)
                || f.Author.Contains(word)
                || f.License.Contains(word)
                || f.Tags.Any(t => t.Name.Contains(word))
                || (f.ProjectId == null && EF.Functions.Collate(f.RelativePath, "utf8mb4_general_ci").Contains(word)));
        }

        foreach (var tag in query.Tags ?? [])
        {
            files = files.Where(f => f.Tags.Any(t => t.Name == tag));
        }

        if (query.CategoryId is { } category)
        {
            files = files.Where(f => f.CategoryId == category);
        }

        if (query.WithoutCategory)
        {
            files = files.Where(f => f.CategoryId == null);
        }

        if (query.WithoutTags)
        {
            files = files.Where(f => !f.Tags.Any());
        }

        if (query.Format is { } format)
        {
            files = files.Where(f => f.Format == format);
        }

        if (query.Status is { } status)
        {
            files = files.Where(f => f.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Material))
        {
            var material = query.Material.Trim();
            files = files.Where(f => f.Material != null && f.Material.Contains(material));
        }

        if (query.MaxPrintHours is { } hours and > 0)
        {
            var seconds = hours * 3600;
            files = files.Where(f => f.PrintSeconds != null && f.PrintSeconds <= seconds);
        }

        if (query.BedX is > 0 and var bedX && query.BedY is > 0 and var bedY && query.BedZ is > 0 and var bedZ)
        {
            // Rotating the model on the bed is allowed; only files with known dimensions can fit.
            files = files.Where(f => f.SizeZ <= bedZ
                && ((f.SizeX <= bedX && f.SizeY <= bedY) || (f.SizeX <= bedY && f.SizeY <= bedX)));
        }

        if (query.Stage is { } stage)
        {
            files = files.Where(f => f.Stage == stage);
        }

        if (query.Favorite is true)
        {
            files = files.Where(f => f.IsFavorite);
        }

        if (query.WantToPrint is true)
        {
            files = files.Where(f => f.WantToPrint);
        }

        if (query.NeverPrinted)
        {
            files = files.Where(f => !db.PrintJobs.Any(j => j.FileId == f.Id && j.Status == PrintJobStatus.Printed));
        }

        if (query.Root is null)
        {
            // A file that also lies in a project is shown once, as the model of the project.
            files = files.Where(NotAlsoInProject(ownerId));
        }

        if (query.Root is { } root)
        {
            // Browsing a folder: the models of projects are managed in their project.
            files = files.Where(f => f.RootKey == root && f.ProjectFileId == null);
        }

        if (folderPrefix is not null)
        {
            files = files.Where(f => f.RelativePath.StartsWith(folderPrefix));
            if (query.Direct)
            {
                // Nothing below a subfolder: no further separator after the prefix.
                var deeper = EscapeLike(folderPrefix) + "%/%";
                files = files.Where(f => !EF.Functions.Like(f.RelativePath, deeper, "\\"));
            }
        }

        return files;
    }

    /// <summary>
    /// A model that was copied into a project (same content) is listed once: the entry of the project counts,
    /// not the one of the import folder it came from.
    /// </summary>
    private Expression<Func<LibraryFile, bool>> NotAlsoInProject(Guid ownerId) =>
        f => f.ProjectFileId != null
            || !db.Files.Any(p => p.OwnerId == ownerId && p.ProjectFileId != null && p.Sha256 == f.Sha256);

    private static string EscapeLike(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal)
        .Replace("_", "\\_", StringComparison.Ordinal);

    public Task<LibraryFile?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
        db.Files.Include(f => f.Tags).Include(f => f.Category)
            .SingleOrDefaultAsync(f => f.Id == id && f.OwnerId == ownerId, cancellationToken);

    public async Task<IReadOnlyList<LibraryFile>> ListVersionGroupsAsync(
        Guid ownerId, IReadOnlyCollection<Guid> groupIds, CancellationToken cancellationToken) =>
        await db.Files.Include(f => f.Tags).Include(f => f.Category)
            .Where(f => f.OwnerId == ownerId && f.VersionGroupId != null && groupIds.Contains(f.VersionGroupId.Value))
            .OrderBy(f => f.VersionLabel).ThenBy(f => f.CreatedAtUtc).ThenBy(f => f.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<LibraryFile>> FindByHashAsync(Guid ownerId, string sha256, CancellationToken cancellationToken) =>
        await db.Files.AsNoTracking().Where(f => f.OwnerId == ownerId && f.Sha256 == sha256).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<(Guid Id, string RelativePath)>> ListEntriesAsync(
        Guid ownerId, string rootKey, CancellationToken cancellationToken)
    {
        var rows = await db.Files.Where(f => f.OwnerId == ownerId && f.RootKey == rootKey)
            .Select(f => new { f.Id, f.RelativePath })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => (r.Id, r.RelativePath))];
    }

    public async Task<IReadOnlyList<(string RootKey, string RelativePath)>> ListPathsAsync(
        Guid ownerId, CancellationToken cancellationToken)
    {
        var rows = await db.Files.Where(f => f.OwnerId == ownerId && f.ProjectFileId == null)
            .Select(f => new { f.RootKey, f.RelativePath })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => (r.RootKey, r.RelativePath))];
    }

    public async Task<IReadOnlyList<Guid>> ListIdsAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await db.Files.Where(f => f.OwnerId == ownerId).Select(f => f.Id).ToListAsync(cancellationToken);

    public void Add(LibraryFile file) => db.Files.Add(file);

    public void Remove(LibraryFile file) => db.Files.Remove(file);

    public async Task<IReadOnlyList<Tag>> GetOrCreateTagsAsync(
        Guid ownerId, IReadOnlyList<string> names, CancellationToken cancellationToken)
    {
        var existing = await db.Tags.Where(t => t.OwnerId == ownerId && names.Contains(t.Name)).ToListAsync(cancellationToken);
        var created = names
            .Where(name => !existing.Any(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)))
            .Select(name => new Tag { OwnerId = ownerId, Name = name })
            .ToList();
        db.Tags.AddRange(created);
        return [.. existing, .. created];
    }

    public async Task<IReadOnlyList<string>> ListTagsAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await db.Files.Where(f => f.OwnerId == ownerId)
            .SelectMany(f => f.Tags)
            .Select(t => t.Name)
            .Distinct()
            .OrderBy(n => n)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<(Guid Id, string Name, int Files)>> ListCategoryUsageAsync(
        Guid ownerId, CancellationToken cancellationToken)
    {
        var usage = await db.Categories.Where(c => c.OwnerId == ownerId)
            .Select(c => new { c.Id, c.Name, Files = db.Files.Where(NotAlsoInProject(ownerId)).Count(f => f.CategoryId == c.Id) })
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);
        return [.. usage.Select(c => (c.Id, c.Name, c.Files))];
    }

    public Task<int> CountWithoutCategoryAsync(Guid ownerId, CancellationToken cancellationToken) =>
        db.Files.Where(NotAlsoInProject(ownerId)).CountAsync(f => f.OwnerId == ownerId && f.CategoryId == null, cancellationToken);

    public Task<int> CountWithoutTagsAsync(Guid ownerId, CancellationToken cancellationToken) =>
        db.Files.Where(NotAlsoInProject(ownerId)).CountAsync(f => f.OwnerId == ownerId && !f.Tags.Any(), cancellationToken);

    public async Task<IReadOnlyList<(string Name, int Files)>> ListTagUsageAsync(
        Guid ownerId, CancellationToken cancellationToken)
    {
        var usage = await db.Tags.Where(t => t.OwnerId == ownerId)
            .Select(t => new { t.Name, Files = db.Files.Where(NotAlsoInProject(ownerId)).Count(f => f.Tags.Contains(t)) })
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
        return [.. usage.Select(t => (t.Name, t.Files))];
    }

    public Task<Tag?> FindTagAsync(Guid ownerId, string name, CancellationToken cancellationToken) =>
        db.Tags.FirstOrDefaultAsync(t => t.OwnerId == ownerId && t.Name == name, cancellationToken);

    public async Task<IReadOnlyList<LibraryFile>> FindFilesWithTagAsync(
        Guid ownerId, Guid tagId, CancellationToken cancellationToken) =>
        await db.Files.Include(f => f.Tags)
            .Where(f => f.OwnerId == ownerId && f.Tags.Any(t => t.Id == tagId))
            .ToListAsync(cancellationToken);

    public void Remove(Tag tag) => db.Tags.Remove(tag);

    public async Task<IReadOnlyList<Category>> ListCategoriesAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await db.Categories.Where(c => c.OwnerId == ownerId).OrderBy(c => c.Name).ToListAsync(cancellationToken);

    public void Add(Category category) => db.Categories.Add(category);

    public void Remove(Category category) => db.Categories.Remove(category);

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public void DiscardTracked() => db.ChangeTracker.Clear();
}
