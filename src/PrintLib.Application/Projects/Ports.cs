using PrintLib.Domain.Projects;

namespace PrintLib.Application.Projects;

/// <summary>All queries are restricted to one owner or to a project of the owner.</summary>
public interface IProjectRepository
{
    Task<IReadOnlyList<Project>> ListAsync(Guid ownerId, CancellationToken cancellationToken);

    Task<Project?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken);

    void Add(Project project);

    void Remove(Project project);

    Task<IReadOnlyList<ProjectFolder>> ListFoldersAsync(Guid projectId, CancellationToken cancellationToken);

    Task<IReadOnlyList<(Guid ProjectId, string Path)>> ListAllFoldersAsync(Guid ownerId, CancellationToken cancellationToken);

    void Add(ProjectFolder folder);

    void Remove(ProjectFolder folder);

    /// <summary>The files of the project, either the ones in use or the ones in the trash.</summary>
    Task<IReadOnlyList<ProjectFile>> ListFilesAsync(Guid projectId, bool trashed, CancellationToken cancellationToken);

    Task<ProjectFile?> FindFileAsync(Guid projectId, Guid fileId, CancellationToken cancellationToken);

    /// <summary>Per project: files in use and files in the trash.</summary>
    Task<IReadOnlyList<(Guid ProjectId, int Files, int Trashed)>> CountFilesAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>The library entries of the models of a project.</summary>
    Task<IReadOnlyList<ModelLink>> ListModelsAsync(Guid projectId, CancellationToken cancellationToken);

    void Add(ProjectFile file);

    void Remove(ProjectFile file);

    Task SaveAsync(CancellationToken cancellationToken);
}

/// <summary>The library entry of a model file inside a project.</summary>
public sealed record ModelLink(Guid ProjectFileId, Guid LibraryFileId, string? ThumbnailVersion);
