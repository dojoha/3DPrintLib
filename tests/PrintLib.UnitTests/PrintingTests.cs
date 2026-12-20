using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Printing;
using PrintLib.Domain.Filaments;
using PrintLib.Domain.Printing;
using PrintLib.Infrastructure.Printing;

namespace PrintLib.UnitTests;

public sealed class PrintingTests
{
    private readonly Guid _user = Guid.NewGuid();
    private readonly FakeFilamentRepository _filaments = new();
    private readonly FakeJobs _jobs = new();
    private readonly PrintingOptions _options = new();
    private readonly Spool _spool;

    public PrintingTests()
    {
        var filament = new Filament { OwnerId = _user, Material = "PLA", ColorName = "Rot", ColorHex = "#ff0000" };
        _spool = new Spool { FilamentId = filament.Id, DiameterMm = 1.75m, WeightGrams = 1000, CreatedAtUtc = DateTime.UtcNow };
        _spool.SetRemaining(100, "Angelegt", DateTime.UtcNow);
        filament.Spools.Add(_spool);
        _filaments.Add(filament);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private ConsumptionBooker Booker => new(_filaments, TimeProvider.System);

    private PrinterMonitor Monitor => new(
        _jobs, Booker, Options.Create(_options), TimeProvider.System, NullLogger<PrinterMonitor>.Instance);

    private PrintJobService Service => new(
        _jobs, null!, _filaments, null!, null!, Booker, Options.Create(_options), TimeProvider.System);

    private PrintJob Job(decimal planned = 40, string code = "0A1B2C3D")
    {
        var job = new PrintJob { OwnerId = _user, ProjectName = "Halter", Code = code, CreatedAtUtc = DateTime.UtcNow };
        job.Slots.Add(new PrintJobSlot { JobId = job.Id, Slot = 1, SpoolId = _spool.Id });
        _jobs.Add(job);
        if (planned > 0)
        {
            job.Slots[0].PlannedGrams = planned;
            job.Status = PrintJobStatus.Sliced;
        }

        return job;
    }

    private Task Printer(string state, int percent = 0, string code = "0A1B2C3D") =>
        Monitor.HandleAsync(new PrinterState(state, $"PL-{code}_Halter_PLA_1h", percent), Token);

    [Fact]
    public async Task BooksAFinishedPrintOnce()
    {
        var job = Job();

        await Printer("RUNNING", 10);
        await Printer("FINISH", 100);
        await Printer("FINISH", 100);

        job.Status.Should().Be(PrintJobStatus.Printed);
        _spool.RemainingGrams.Should().Be(60);
        _filaments.Bookings.Where(b => b.JobId == job.Id).Should().ContainSingle().Which.ChangeGrams.Should().Be(-40);
    }

    [Fact]
    public async Task NotesWhenAPrintStartedAndEnded()
    {
        var job = Job();

        await Printer("RUNNING", 10);
        var started = job.StartedAtUtc;
        await Printer("RUNNING", 50);
        await Printer("FINISH", 100);

        started.Should().NotBeNull();
        job.StartedAtUtc.Should().Be(started);
        job.FinishedAtUtc.Should().BeOnOrAfter(started!.Value);
        job.ErrorCode.Should().BeNull();
    }

    [Fact]
    public async Task KeepsTheErrorCodeOfAFailedPrint()
    {
        var job = Job();

        await Printer("RUNNING", 30);
        await Monitor.HandleAsync(new PrinterState("FAILED", "PL-0A1B2C3D_Halter_PLA_1h", 30, 83902476), Token);

        job.Status.Should().Be(PrintJobStatus.Aborted);
        job.ErrorCode.Should().Be(83902476);
    }

    [Fact]
    public async Task AnOldFinishDoesNotBookAJobThatWasNeverSeenPrinting()
    {
        var job = Job();

        await Printer("FINISH", 100);

        job.Status.Should().Be(PrintJobStatus.Sliced);
        _spool.RemainingGrams.Should().Be(100);
    }

    [Fact]
    public async Task AnAbortedPrintIsBookedByItsProgress()
    {
        var job = Job();

        await Printer("RUNNING", 25);
        await Printer("FAILED", 0);

        job.Status.Should().Be(PrintJobStatus.Aborted);
        _spool.RemainingGrams.Should().Be(90);
    }

    [Fact]
    public async Task OrTheUserIsAsked()
    {
        _options.AbortBooking = AbortBooking.Ask;
        var job = Job();

        await Printer("RUNNING", 50);
        await Printer("FAILED", 50);

        job.Status.Should().Be(PrintJobStatus.NeedsReview);
        _spool.RemainingGrams.Should().Be(100);

        await Service.BookAsync(_user, job.Id, 30, Token);
        _spool.RemainingGrams.Should().Be(88);
    }

    [Fact]
    public async Task TheStockNeverDropsBelowZeroAndAWarningSaysSo()
    {
        var job = Job(planned: 250);

        await Printer("RUNNING");
        await Printer("FINISH", 100);

        _spool.RemainingGrams.Should().Be(0);
        job.Slots[0].BookedGrams.Should().Be(100);
        job.Warning.Should().Contain("stockLow").And.Contain("100");
    }

    [Fact]
    public async Task ABookingCanBeUndoneAndIsNotRepeatedByThePrinter()
    {
        var job = Job();
        await Printer("RUNNING");
        await Printer("FINISH", 100);

        await Service.RevertAsync(_user, job.Id, Token);
        await Printer("FINISH", 100);

        job.Status.Should().Be(PrintJobStatus.Reverted);
        _spool.RemainingGrams.Should().Be(100);
    }

    [Fact]
    public async Task PrintingTheSameFileAgainIsANewJob()
    {
        Job();
        await Printer("RUNNING");
        await Printer("FINISH", 100);

        await Printer("RUNNING", 1);
        await Printer("FINISH", 100);

        _jobs.Jobs.Should().HaveCount(2).And.OnlyContain(j => j.Status == PrintJobStatus.Printed);
        _spool.RemainingGrams.Should().Be(20);
    }

    [Fact]
    public async Task AMissedEndAsksTheUser()
    {
        var first = Job();
        var second = Job(code: "FFFFFFFF");
        await Printer("RUNNING");

        await Printer("RUNNING", 1, "FFFFFFFF");

        first.Status.Should().Be(PrintJobStatus.NeedsReview);
        second.Status.Should().Be(PrintJobStatus.Printing);
    }

    [Fact]
    public async Task SlicingAgainReplacesThePlanAndLeavesTheStock()
    {
        var job = Job(planned: 0);
        var report = new SliceReport("PL-0a1b2c3d_Halter_PLA_2h.gcode", [new(1, 12.5m, 4000), new(2, 3, 900)], 7200);

        await Service.ReportSliceAsync(_user, report, Token);
        await Service.ReportSliceAsync(_user, report with { Filaments = [new(1, 10, 3000)] }, Token);

        _jobs.Jobs.Should().ContainSingle();
        job.Status.Should().Be(PrintJobStatus.Sliced);
        job.Slots.Should().HaveCount(2);
        job.Slots.Single(s => s.Slot == 1).PlannedGrams.Should().Be(10);
        job.Slots.Single(s => s.Slot == 2).PlannedGrams.Should().BeNull();
        _spool.RemainingGrams.Should().Be(100);
    }

    [Fact]
    public async Task WithoutACodeTheProjectNameFindsTheJob()
    {
        var job = Job(planned: 0);

        var found = await Service.ReportSliceAsync(_user, new("Halter_PLA_1h30m.gcode", [new(1, 5, null)], null), Token);

        found.Should().BeSameAs(job);
    }

    [Fact]
    public async Task ReportsOnlyReachTheJobsOfTheirUser()
    {
        Job();

        var report = () => Service.ReportSliceAsync(Guid.NewGuid(), new("PL-0A1B2C3D_x", [new(1, 5, null)], null), Token);

        await report.Should().ThrowAsync<AppException>();
    }

    [Theory]
    [InlineData("PL-0A1B2C3D_Halter_PLA_1h.gcode", "0A1B2C3D")]
    [InlineData("/cache/pl-0a1b2c3d_x.gcode.3mf", "0A1B2C3D")]
    [InlineData("Halter.gcode", null)]
    public void FindsTheCodeInTheName(string name, string? code) => JobCode.Find(name).Should().Be(code);

    [Fact]
    public void CollectsThePartialReportsOfThePrinter()
    {
        var report = new BambuReport();
        PrinterState? Apply(string json) => report.Apply(Encoding.UTF8.GetBytes(json));

        Apply("""{"print":{"gcode_state":"RUNNING","subtask_name":"PL-1","mc_percent":3}}""");

        Apply("""{"print":{"mc_percent":40}}""").Should().Be(new PrinterState("RUNNING", "PL-1", 40));
        Apply("""{"print":{"nozzle_temper":200}}""").Should().BeNull();
        Apply("not json").Should().BeNull();
        Apply("""{"print":{"gcode_state":"FINISH"}}""").Should().Be(new PrinterState("FINISH", "PL-1", 40));
    }

    private sealed class FakeJobs : IPrintJobRepository
    {
        public List<PrintJob> Jobs { get; } = [];

        private IEnumerable<PrintJob> Newest => Enumerable.Reverse(Jobs);

        public Task<PrintJob?> FindAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Jobs.FirstOrDefault(j => j.Id == id && j.OwnerId == ownerId));

        public Task<IReadOnlyList<PrintJob>> ListAsync(Guid ownerId, int count, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PrintJob>>([.. Newest.Where(j => j.OwnerId == ownerId)]);

        public Task<PrintJob?> FindByCodeAsync(Guid? ownerId, string code, CancellationToken cancellationToken) =>
            Task.FromResult(Newest.FirstOrDefault(j => j.Code == code && (ownerId is null || j.OwnerId == ownerId)));

        public Task<PrintJob?> FindByNameAsync(Guid ownerId, string projectName, CancellationToken cancellationToken) =>
            Task.FromResult(Newest.FirstOrDefault(j => j.OwnerId == ownerId && j.ProjectName == projectName));

        public Task<IReadOnlyList<PrintJob>> ListByFileAsync(Guid ownerId, Guid fileId, int count, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PrintJob>>([.. Newest.Where(j => j.OwnerId == ownerId && j.FileId == fileId).Take(count)]);

        public Task<IReadOnlyList<FinishedPrint>> ListFinishedAsync(Guid ownerId, IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<FinishedPrint>>([.. Jobs
                .Where(j => j.OwnerId == ownerId && j.FileId is { } id && fileIds.Contains(id) && j.Status is PrintJobStatus.Printed or PrintJobStatus.Aborted)
                .Select(j => new FinishedPrint(j.FileId!.Value, j.Status, j.FinishedAtUtc ?? j.CreatedAtUtc))]);

        public Task<IReadOnlyList<PrintJob>> ListPrintingAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PrintJob>>([.. Jobs.Where(j => j.Status == PrintJobStatus.Printing)]);

        public Task<IReadOnlyList<SpoolBooking>> ListBookingsAsync(Guid jobId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SpoolBooking>>([]);

        public Task<SlicerToken?> FindTokenAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<SlicerToken?>(null);

        public Task<SlicerToken?> FindTokenByHashAsync(string hash, CancellationToken cancellationToken) =>
            Task.FromResult<SlicerToken?>(null);

        public void Add(PrintJob job) => Jobs.Add(job);

        public void Add(PrintJobSlot slot)
        {
        }

        public void Add(SlicerToken token)
        {
        }

        public void Remove(PrintJob job) => Jobs.Remove(job);

        public Task SaveAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
