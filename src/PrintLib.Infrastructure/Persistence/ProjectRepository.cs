using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Projects;
using PrintLib.Domain.Projects;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class ProjectRepository(AppDbContext db) : IProjectRepository
{
    public async Task<IReadOnlyList<Project>> ListAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await db.Projects.Include(p => p.Tags).Include(p => p.Category)
            .Where(p => p.OwnerId == ownerId).OrderBy(p => p.Name).ToListAsync(cancellationToken);

    public Task<Project?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
        db.Projects.Include(p => p.Tags).Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.OwnerId == ownerId && p.Id == id, cancellationToken);

    public void Add(Project project) => db.Projects.Add(project);

    public void Remove(Project project) => db.Projects.Remove(project);

    public async Task<IReadOnlyList<ProjectFolder>> ListFoldersAsync(Guid projectId, CancellationToken cancellationToken) =>
        await db.ProjectFolders.Where(f => f.ProjectId == projectId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<(Guid ProjectId, string Path)>> ListAllFoldersAsync(
        Guid ownerId, CancellationToken cancellationToken)
    {
        var rows = await db.ProjectFolders
            .Where(f => db.Projects.Any(p => p.Id == f.ProjectId && p.OwnerId == ownerId))
            .Select(f => new { f.ProjectId, f.Path })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => (r.ProjectId, r.Path))];
    }

    public void Add(ProjectFolder folder) => db.ProjectFolders.Add(folder);

    public void Remove(ProjectFolder folder) => db.ProjectFolders.Remove(folder);

    public async Task<IReadOnlyList<ProjectFile>> ListFilesAsync(
        Guid projectId, bool trashed, CancellationToken cancellationToken) =>
        await db.ProjectFiles
            .Where(f => f.ProjectId == projectId && (f.DeletedAtUtc != null) == trashed)
            .ToListAsync(cancellationToken);

    public Task<ProjectFile?> FindFileAsync(Guid projectId, Guid fileId, CancellationToken cancellationToken) =>
        db.ProjectFiles.FirstOrDefaultAsync(f => f.ProjectId == projectId && f.Id == fileId, cancellationToken);

    public async Task<IReadOnlyList<(Guid ProjectId, int Files, int Trashed)>> CountFilesAsync(
        Guid ownerId, CancellationToken cancellationToken)
    {
        var rows = await db.ProjectFiles.Where(f => f.OwnerId == ownerId)
            .GroupBy(f => f.ProjectId)
            .Select(g => new { ProjectId = g.Key, Files = g.Count(f => f.DeletedAtUtc == null), Trashed = g.Count(f => f.DeletedAtUtc != null) })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => (r.ProjectId, r.Files, r.Trashed))];
    }

    public async Task<IReadOnlyList<ModelLink>> ListModelsAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await db.Files.Where(f => f.ProjectId == projectId && f.ProjectFileId != null)
            .Select(f => new { f.ProjectFileId, f.Id, f.ThumbnailVersion })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new ModelLink(r.ProjectFileId!.Value, r.Id, r.ThumbnailVersion))];
    }

    public void Add(ProjectFile file) => db.ProjectFiles.Add(file);

    public void Remove(ProjectFile file) => db.ProjectFiles.Remove(file);

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
