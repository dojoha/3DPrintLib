using PrintLib.Application.Common;
using PrintLib.Application.Printing;
using PrintLib.Domain.Printing;

namespace PrintLib.UnitTests;

public sealed class PrintHistoryTests
{
    private readonly Guid _user = Guid.NewGuid();
    private readonly Guid _file = Guid.NewGuid();
    private readonly FakeJobs _jobs = new();

    private PrintHistoryService Service(Guid? user = null) =>
        new(_jobs, null!, new FakeUser(user ?? _user), TimeProvider.System, new LogPrintValidator());

    private PrintJob Add(PrintJobStatus status, DateTime at, Guid? owner = null)
    {
        var job = new PrintJob
        {
            OwnerId = owner ?? _user,
            FileId = _file,
            ProjectName = "Halter",
            Status = status,
            CreatedAtUtc = at,
            FinishedAtUtc = at,
        };
        _jobs.Jobs.Add(job);
        return job;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CountsPrintedAndFailedAndKnowsTheLastSuccess()
    {
        Add(PrintJobStatus.Printed, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Add(PrintJobStatus.Printed, new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc));
        Add(PrintJobStatus.Aborted, new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));

        var summary = (await Service().SummariesAsync([_file], Token))[_file];

        summary.Should().Be(new PrintSummary(2, 1, new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task FilesWithoutPrintsAreLeftOut() =>
        (await Service().SummariesAsync([Guid.NewGuid()], Token)).Should().BeEmpty();

    [Fact]
    public async Task AnEntryCanOnlyBeDeletedByItsOwner()
    {
        var job = Add(PrintJobStatus.Printed, DateTime.UtcNow);

        var stranger = () => Service(Guid.NewGuid()).DeleteAsync(job.Id, Token);
        await stranger.Should().ThrowAsync<AppException>();
        _jobs.Jobs.Should().ContainSingle();

        await Service().DeleteAsync(job.Id, Token);
        _jobs.Jobs.Should().BeEmpty();
    }

    private sealed class FakeUser(Guid id) : ICurrentUser
    {
        public Guid Id { get; } = id;
    }

    private sealed class FakeJobs : IPrintJobRepository
    {
        public List<PrintJob> Jobs { get; } = [];

        public Task<PrintJob?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Jobs.FirstOrDefault(j => j.Id == id && j.OwnerId == ownerId));

        public Task<IReadOnlyList<PrintJob>> ListByFileAsync(Guid ownerId, Guid fileId, int count, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PrintJob>>([.. Jobs.Where(j => j.OwnerId == ownerId && j.FileId == fileId).Take(count)]);

        public Task<IReadOnlyList<FinishedPrint>> ListFinishedAsync(Guid ownerId, IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<FinishedPrint>>([.. Jobs
                .Where(j => j.OwnerId == ownerId && j.FileId is { } f && fileIds.Contains(f))
                .Select(j => new FinishedPrint(j.FileId!.Value, j.Status, j.FinishedAtUtc ?? j.CreatedAtUtc))]);

        public void Add(PrintJob job) => Jobs.Add(job);

        public void Remove(PrintJob job) => Jobs.Remove(job);

        public Task SaveAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
