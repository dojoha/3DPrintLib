using PrintLib.Application.Users;

namespace PrintLib.Application.Library;

/// <summary>Deletes the thumbnails of a deleted user. Their model files stay on disk.</summary>
public sealed class ThumbnailCleanup(ILibraryRepository repository, IThumbnailStore thumbnails) : IUserDataCleanup
{
    public async Task<Action> PrepareAsync(Guid userId, CancellationToken cancellationToken)
    {
        var ids = await repository.ListIdsAsync(userId, cancellationToken);
        return () =>
        {
            foreach (var id in ids)
            {
                thumbnails.Delete(id);
            }
        };
    }
}
