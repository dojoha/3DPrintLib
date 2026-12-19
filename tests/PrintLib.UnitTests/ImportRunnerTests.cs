using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PrintLib.Application.Import;
using PrintLib.Application.Library;
using PrintLib.Application.Processing;
using PrintLib.Application.Storage;
using PrintLib.Domain.Import;
using PrintLib.Domain.Library;
using PrintLib.Infrastructure.Files;
using PrintLib.Infrastructure.Parsers;
using PrintLib.TestData;

namespace PrintLib.UnitTests;

public sealed class ImportRunnerTests : IDisposable
{
    private readonly string _base = Directory.CreateTempSubdirectory("printlib-import-").FullName;
    private readonly StorageLayout _layout;
    private readonly FakeImportStore _store = new();
    private readonly FakeLibrary _library = new();
    private readonly Guid _user = Guid.NewGuid();

    public ImportRunnerTests()
    {
        var import = Path.Combine(_base, "import");
        _layout = StorageLayout.Parse(new StorageOptions
        {
            LibraryPath = Path.Combine(_base, "library"),
            ThumbnailPath = Path.Combine(_base, "thumbnails"),
            ImportRoots = $"daten={import}",
        });
        Directory.CreateDirectory(import);
        File.WriteAllBytes(Path.Combine(import, "a.stl"), TestModels.BinaryStl());
        File.WriteAllBytes(Path.Combine(import, "kopie.stl"), TestModels.BinaryStl());
        File.WriteAllText(Path.Combine(import, "kaputt.stl"), "kein Modell");
        File.WriteAllBytes(Path.Combine(import, "z.3mf"), TestModels.ThreeMf());
        _store.SetGrantsAsync(_user, ["daten"], CancellationToken.None);
    }

    public void Dispose() => Directory.Delete(_base, recursive: true);

    private async Task<ImportJobSnapshot> Run(
        bool dryRun = false, ImportSettings? settings = null, Action<ImportJob>? onFirstStored = null, int parallelism = 4)
    {
        var runner = new ImportRunner(
            _library, _store, new DirectoryScanner(), new FileStorage(_layout), new ThumbnailStore(_layout),
            [new StlParser(), new ThreeMfParser()], _layout, TimeProvider.System,
            Options.Create(new LibraryOptions()), Options.Create(new ProcessingOptions { ImportParallelism = parallelism }),
            new MemoryBudget(1024 * 1024), NullLogger<ImportRunner>.Instance);
        using var job = new ImportJob
        {
            OwnerId = _user,
            RootKey = "daten",
            Folder = string.Empty,
            Settings = settings ?? new ImportSettings(),
            DryRun = dryRun,
            CreatedAtUtc = DateTime.UtcNow,
        };
        if (onFirstStored is not null)
        {
            _library.OnAdd = () =>
            {
                _library.OnAdd = null;
                onFirstStored(job);
            };
        }

        await runner.RunAsync(job, TestContext.Current.CancellationToken);
        return job.Snapshot(withEntries: true);
    }

    [Fact]
    public async Task ReferencesFilesInPlaceAndGoesOnAfterABrokenFile()
    {
        var result = await Run();

        result.State.Should().Be(ImportJobState.Completed);
        (result.Found, result.Imported, result.Duplicates, result.Failed).Should().Be((4, 2, 1, 1));
        _library.Files.Select(f => (f.RootKey, f.RelativePath)).Should().Equal(("daten", "a.stl"), ("daten", "z.3mf"));
        result.Entries.Single(e => e.Outcome == ImportOutcome.Failed).Reason.Should().NotBeNull();
        Directory.Exists(Path.Combine(_base, "library")).Should().BeFalse("nothing is copied");
    }

    [Fact]
    public async Task AStoppedRunFinishesTheFilesItStartedAndSavesNothingElse()
    {
        // With four workers all files are already being read when the first one is stored.
        var result = await Run(onFirstStored: job => job.Cancel());

        result.State.Should().Be(ImportJobState.Cancelled);
        result.CancelRequested.Should().BeTrue();
        _library.Files.Should().HaveCount(2, "the files that were started are finished");
        _store.Sources.Should().BeEmpty("a stopped run does not remember the folder");
    }

    [Fact]
    public async Task AStoppedRunStartsNoFurtherFile()
    {
        var result = await Run(onFirstStored: job => job.Cancel(), parallelism: 1);

        result.State.Should().Be(ImportJobState.Cancelled);
        result.Imported.Should().BeLessThan(2);
        (result.Imported + result.Duplicates + result.Failed + result.Skipped).Should().BeLessThan(4);
    }

    [Fact]
    public async Task ADryRunReportsTheSameAndStoresNothing()
    {
        var result = await Run(dryRun: true);

        (result.Imported, result.Duplicates, result.Failed).Should().Be((2, 1, 1));
        _library.Files.Should().BeEmpty();
        _store.Sources.Should().BeEmpty();
    }

    [Fact]
    public async Task SkipsKnownPathsOnTheSecondRun()
    {
        await Run();

        var second = await Run();

        (second.Imported, second.Skipped, second.Duplicates).Should().Be((0, 2, 1));
        _library.Files.Should().HaveCount(2);
    }

    [Fact]
    public async Task RemovesEntriesOfFilesThatWereDeleted()
    {
        await Run();
        File.Delete(Path.Combine(_base, "import", "z.3mf"));

        var dry = await Run(dryRun: true);
        _library.Files.Should().HaveCount(2, "a dry run changes nothing");
        dry.Removed.Should().Be(1);

        var result = await Run();

        result.Removed.Should().Be(1);
        result.Entries.Single(e => e.Outcome == ImportOutcome.Removed).Path.Should().Be("z.3mf");
        _library.Files.Select(f => f.RelativePath).Should().Equal("a.stl");
    }

    [Fact]
    public async Task KeepsEntriesOfFilesThatOnlyTheFiltersSkip()
    {
        await Run();

        var result = await Run(settings: new ImportSettings { ExcludePatterns = ["*.3mf"] });

        result.Removed.Should().Be(0);
        _library.Files.Should().HaveCount(2);
    }

    [Fact]
    public async Task RemovesNothingIfTheFolderLooksLikeAnUnconnectedDrive()
    {
        await Run();
        foreach (var file in Directory.GetFiles(Path.Combine(_base, "import")))
        {
            File.Delete(file);
        }

        var result = await Run();

        result.Removed.Should().Be(0);
        result.Notice.Should().NotBeNull();
        _library.Files.Should().HaveCount(2);
    }

    [Fact]
    public async Task CanImportDuplicatesWithAMark()
    {
        await Run(settings: new ImportSettings { Duplicates = DuplicateHandling.Mark, Tags = ["Import"] });

        _library.Files.Single(f => f.RelativePath == "kopie.stl").Tags.Select(t => t.Name)
            .Should().BeEquivalentTo("Import", ImportSettings.DuplicateTag);
    }

    [Fact]
    public async Task KeepsTheOrderOfTheScanWhenReadingInParallel()
    {
        // Far more files than are read at once, every second one with the content of "a.stl".
        for (var i = 0; i < 40; i++)
        {
            var content = i % 2 == 0 ? TestModels.BinaryStl() : [.. TestModels.ThreeMf()];
            var name = i % 2 == 0 ? $"b{i:00}.stl" : $"b{i:00}.3mf";
            File.WriteAllBytes(Path.Combine(_base, "import", name), content);
        }

        var result = await Run();

        (result.Found, result.Imported, result.Failed).Should().Be((44, 2, 1));
        result.Duplicates.Should().Be(41);
        result.Entries.Select(e => e.Path).Where(p => p != "kaputt.stl").Should().BeInAscendingOrder(StringComparer.OrdinalIgnoreCase);
        _library.Files.Select(f => f.RelativePath).Should().Equal("a.stl", "b01.3mf");
    }

    [Fact]
    public async Task NeedsTheGrantOfAnAdministrator()
    {
        await _store.SetGrantsAsync(_user, [], TestContext.Current.CancellationToken);

        var result = await Run();

        result.State.Should().Be(ImportJobState.Failed);
        _library.Files.Should().BeEmpty();
    }

    /// <summary>Only what the import uses.</summary>
    private sealed class FakeLibrary : ILibraryRepository
    {
        public List<LibraryFile> Files { get; } = [];

        public Action? OnAdd { get; set; }

        public Task<IReadOnlyList<LibraryFile>> ListVersionGroupsAsync(Guid ownerId, IReadOnlyCollection<Guid> groupIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LibraryFile>>([.. Files.Where(f => f.VersionGroupId is { } g && groupIds.Contains(g))]);

        public Task<IReadOnlyList<LibraryFile>> FindByHashAsync(Guid ownerId, string sha256, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LibraryFile>>([.. Files.Where(f => f.Sha256 == sha256)]);

        public Task<IReadOnlyList<(string RootKey, string RelativePath)>> ListPathsAsync(Guid ownerId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<(string, string)>>([.. Files.Select(f => (f.RootKey, f.RelativePath))]);

        public Task<IReadOnlyList<Tag>> GetOrCreateTagsAsync(Guid ownerId, IReadOnlyList<string> names, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Tag>>([.. names.Select(n => new Tag { OwnerId = ownerId, Name = n })]);

        public void Add(LibraryFile file)
        {
            Files.Add(file);
            OnAdd?.Invoke();
        }

        public Task SaveAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void DiscardTracked()
        {
        }

        public Task<Page<LibraryFile>> SearchAsync(Guid ownerId, FileQuery query, string? folderPrefix, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<LibraryFile?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Files.FirstOrDefault(f => f.Id == id));

        public Task<IReadOnlyList<(Guid Id, string RelativePath)>> ListEntriesAsync(Guid ownerId, string rootKey, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<(Guid, string)>>([.. Files.Where(f => f.RootKey == rootKey).Select(f => (f.Id, f.RelativePath))]);

        public Task<IReadOnlyList<Guid>> ListIdsAsync(Guid ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public void Remove(LibraryFile file) => Files.Remove(file);

        public Task<IReadOnlyList<string>> ListTagsAsync(Guid ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<(Guid Id, string Name, int Files)>> ListCategoryUsageAsync(Guid ownerId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> CountWithoutCategoryAsync(Guid ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<int> CountWithoutTagsAsync(Guid ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<(string Name, int Files)>> ListTagUsageAsync(Guid ownerId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Tag?> FindTagAsync(Guid ownerId, string name, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<LibraryFile>> FindFilesWithTagAsync(Guid ownerId, Guid tagId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Remove(Tag tag) => throw new NotSupportedException();

        public Task<IReadOnlyList<Category>> ListCategoriesAsync(Guid ownerId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Add(Category category) => throw new NotSupportedException();

        public void Remove(Category category) => throw new NotSupportedException();
    }
}
