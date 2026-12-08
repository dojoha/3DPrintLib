using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Import;
using PrintLib.Domain.Import;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class ImportStore(AppDbContext db) : IImportStore
{
    public async Task<IReadOnlyList<string>> ListGrantsAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.ImportGrants.Where(g => g.UserId == userId).Select(g => g.RootKey).ToListAsync(cancellationToken);

    public async Task SetGrantsAsync(Guid userId, IReadOnlyList<string> rootKeys, CancellationToken cancellationToken)
    {
        var existing = await db.ImportGrants.Where(g => g.UserId == userId).ToListAsync(cancellationToken);
        db.ImportGrants.RemoveRange(existing.Where(g => !rootKeys.Contains(g.RootKey)));
        db.ImportGrants.AddRange(rootKeys
            .Where(key => existing.All(g => g.RootKey != key))
            .Select(key => new ImportGrant { UserId = userId, RootKey = key }));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ImportSource>> ListSourcesAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await db.ImportSources.AsNoTracking().Where(s => s.OwnerId == ownerId)
            .OrderBy(s => s.RootKey).ThenBy(s => s.Folder)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ImportSource>> ListDueSourcesAsync(DateTime beforeUtc, CancellationToken cancellationToken) =>
        await db.ImportSources.AsNoTracking().Where(s => s.RescanEnabled && s.LastRunUtc < beforeUtc)
            .OrderBy(s => s.LastRunUtc)
            .ToListAsync(cancellationToken);

    public async Task SaveSourceAsync(ImportSource source, CancellationToken cancellationToken)
    {
        var existing = await db.ImportSources.SingleOrDefaultAsync(
            s => s.OwnerId == source.OwnerId && s.RootKey == source.RootKey && s.Folder == source.Folder, cancellationToken);
        if (existing is null)
        {
            db.ImportSources.Add(source);
        }
        else
        {
            existing.Settings = source.Settings;
            existing.RescanEnabled = source.RescanEnabled;
            existing.LastRunUtc = source.LastRunUtc;
        }

        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    public Task RemoveSourceAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
        db.ImportSources.Where(s => s.OwnerId == ownerId && s.Id == id).ExecuteDeleteAsync(cancellationToken);
}
