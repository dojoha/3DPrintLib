using FluentValidation;
using PrintLib.Application.Common;
using PrintLib.Application.Library;
using PrintLib.Application.Storage;
using PrintLib.Application.Users;
using PrintLib.Domain.Import;

namespace PrintLib.Application.Import;

public sealed record StartImportRequest(
    string RootKey, string? Folder, bool DryRun, bool? Rescan, ImportSettings? Settings);

public sealed record UserImportRoots(IReadOnlyList<string> Available, IReadOnlyList<string> Granted);

public sealed class StartImportValidator : AbstractValidator<StartImportRequest>
{
    public StartImportValidator()
    {
        RuleFor(r => r.RootKey).NotEmpty().MaximumLength(64);
        RuleFor(r => r.Folder).MaximumLength(500);
        When(r => r.Settings is not null, () =>
        {
            RuleFor(r => r.Settings!.MaximumDepth).InclusiveBetween(0, 100);
            RuleFor(r => r.Settings!.ExcludePatterns).NotNull().Must(p => p is null || p.Count <= 50)
                .WithMessage("Höchstens 50 Ausschlussmuster.").WithErrorCode("maxPatterns").WithState(_ => new { max = 50 });
            RuleForEach(r => r.Settings!.ExcludePatterns).NotEmpty().MaximumLength(100);
            RuleFor(r => r.Settings!.Tags).NotNull().Must(t => t is null || t.Count <= 29).WithMessage("Höchstens 29 Tags.").WithErrorCode("maxTags").WithState(_ => new { max = 29 });
            RuleForEach(r => r.Settings!.Tags).NotEmpty().MaximumLength(50);
            RuleFor(r => r.Settings!.Duplicates).IsInEnum();
        });
    }
}

/// <summary>Import operations of the signed in user, and the grants managed by administrators.</summary>
public sealed class ImportService(
    IImportStore store,
    IDirectoryScanner scanner,
    ILibraryRepository repository,
    IUserStore users,
    ImportJobs jobs,
    StorageLayout layout,
    ICurrentUser currentUser,
    TimeProvider time,
    IValidator<StartImportRequest> validator)
{
    public async Task<IReadOnlyList<StorageRoot>> ListRootsAsync(CancellationToken cancellationToken)
    {
        var granted = await store.ListGrantsAsync(currentUser.Id, cancellationToken);
        // The model folder itself is open to everybody; further read-only folders need a grant.
        return [layout.Library, .. layout.ImportRoots.Where(r => granted.Contains(r.Key))];
    }

    public async Task<IReadOnlyList<string>> ListFoldersAsync(string rootKey, string? folder, CancellationToken cancellationToken)
    {
        var root = await RootAsync(rootKey, cancellationToken);
        return scanner.ListFolders(root, ImportPath.Folder(root, folder));
    }

    public async Task<ImportJob> StartAsync(StartImportRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var root = await RootAsync(request.RootKey, cancellationToken);
        var settings = request.Settings ?? new ImportSettings();
        if (settings.CategoryId is { } category
            && (await repository.ListCategoriesAsync(currentUser.Id, cancellationToken)).All(c => c.Id != category))
        {
            throw new AppException(ErrorKind.Invalid, "categoryUnknown", "Die Kategorie gibt es nicht.");
        }

        var job = new ImportJob
        {
            OwnerId = currentUser.Id,
            RootKey = root.Key,
            Folder = ImportPath.Folder(root, request.Folder),
            Settings = settings with
            {
                Tags = [.. settings.Tags.Select(t => t.Trim()).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)],
            },
            DryRun = request.DryRun,
            Rescan = request.Rescan,
            CreatedAtUtc = time.GetUtcNow().UtcDateTime,
        };
        jobs.Enqueue(job);
        return job;
    }

    public IReadOnlyList<ImportJob> ListJobs() => jobs.List(currentUser.Id);

    public ImportJob GetJob(Guid id) =>
        jobs.Find(currentUser.Id, id) ?? throw new AppException(ErrorKind.NotFound, "importNotFound", "Import nicht gefunden.");

    public void CancelJob(Guid id) => GetJob(id).Cancel();

    public Task<IReadOnlyList<ImportSource>> ListSourcesAsync(CancellationToken cancellationToken) =>
        store.ListSourcesAsync(currentUser.Id, cancellationToken);

    public async Task SetRescanAsync(Guid id, bool enabled, CancellationToken cancellationToken)
    {
        var source = (await ListSourcesAsync(cancellationToken)).FirstOrDefault(s => s.Id == id)
            ?? throw new AppException(ErrorKind.NotFound, "directoryNotFound", "Verzeichnis nicht gefunden.");
        source.RescanEnabled = enabled;
        await store.SaveSourceAsync(source, cancellationToken);
    }

    /// <summary>Forgets the directory. Imported files stay in the library.</summary>
    public Task RemoveSourceAsync(Guid id, CancellationToken cancellationToken) =>
        store.RemoveSourceAsync(currentUser.Id, id, cancellationToken);

    public async Task<UserImportRoots> GetUserRootsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await EnsureUserAsync(userId, cancellationToken);
        var available = layout.ImportRoots.Select(r => r.Key).ToList();
        var granted = await store.ListGrantsAsync(userId, cancellationToken);
        return new UserImportRoots(available, [.. granted.Where(available.Contains)]);
    }

    public async Task SetUserRootsAsync(Guid userId, IReadOnlyList<string> rootKeys, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rootKeys);
        await EnsureUserAsync(userId, cancellationToken);
        if (rootKeys.Any(key => layout.ImportRoots.All(r => r.Key != key)))
        {
            throw new AppException(ErrorKind.Invalid, "rootNotConfigured", "Dieses Modell-Verzeichnis ist nicht konfiguriert.");
        }

        await store.SetGrantsAsync(userId, [.. rootKeys.Distinct(StringComparer.Ordinal)], cancellationToken);
    }

    private async Task<StorageRoot> RootAsync(string rootKey, CancellationToken cancellationToken) =>
        (await ListRootsAsync(cancellationToken)).FirstOrDefault(r => r.Key == rootKey)
        ?? throw new AppException(ErrorKind.Forbidden, "rootNotShared", "Für dieses Modell-Verzeichnis besteht keine Freigabe.");

    private async Task EnsureUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await users.FindByIdAsync(userId, cancellationToken) is null)
        {
            throw new AppException(ErrorKind.NotFound, "userNotFound", "Benutzer nicht gefunden.");
        }
    }
}
