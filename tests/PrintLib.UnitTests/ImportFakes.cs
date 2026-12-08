using PrintLib.Application.Import;
using PrintLib.Domain.Import;

namespace PrintLib.UnitTests;

internal sealed class FakeImportStore : IImportStore
{
    private readonly Dictionary<Guid, IReadOnlyList<string>> _grants = [];

    public List<ImportSource> Sources { get; } = [];

    public Task<IReadOnlyList<string>> ListGrantsAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(_grants.GetValueOrDefault(userId) ?? []);

    public Task SetGrantsAsync(Guid userId, IReadOnlyList<string> rootKeys, CancellationToken cancellationToken)
    {
        _grants[userId] = rootKeys;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ImportSource>> ListSourcesAsync(Guid ownerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ImportSource>>([.. Sources.Where(s => s.OwnerId == ownerId)]);

    public Task<IReadOnlyList<ImportSource>> ListDueSourcesAsync(DateTime beforeUtc, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ImportSource>>([.. Sources.Where(s => s.RescanEnabled && s.LastRunUtc < beforeUtc)]);

    public Task SaveSourceAsync(ImportSource source, CancellationToken cancellationToken)
    {
        Sources.RemoveAll(s => s.OwnerId == source.OwnerId && s.RootKey == source.RootKey && s.Folder == source.Folder);
        Sources.Add(source);
        return Task.CompletedTask;
    }

    public Task RemoveSourceAsync(Guid ownerId, Guid id, CancellationToken cancellationToken)
    {
        Sources.RemoveAll(s => s.OwnerId == ownerId && s.Id == id);
        return Task.CompletedTask;
    }
}
