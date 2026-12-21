using PrintLib.Application.Common;
using PrintLib.Application.Filaments;
using PrintLib.Application.Library;
using PrintLib.Application.Printing;
using PrintLib.Domain.Filaments;
using PrintLib.Domain.Library;
using PrintLib.Domain.Printing;

namespace PrintLib.UnitTests;

public sealed class PrintHistoryTests
{
    private readonly Guid _user = Guid.NewGuid();
    private readonly Guid _file = Guid.NewGuid();
    private readonly FakeJobs _jobs = new();
    private readonly List<Filament> _stock = [];
    private readonly List<SpoolBooking> _bookings = [];
    private readonly List<LibraryFile> _files = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private PrintHistoryService Service(Guid? user = null)
    {
        var (library, libraryHandlers) = Stub.Of<ILibraryRepository>();
        libraryHandlers.Handlers["FindAsync"] = a => Task.FromResult(_files.FirstOrDefault(f => f.Id == (Guid)a[1]!));
        libraryHandlers.Handlers["SearchAsync"] = a => Task.FromResult(new Page<LibraryFile>(_files, _files.Count));
        var (filaments, filamentHandlers) = Stub.Of<IFilamentRepository>();
        filamentHandlers.Handlers["FindSpoolAsync"] = a =>
            Task.FromResult(_stock.SelectMany(f => f.Spools).FirstOrDefault(s => s.Id == (Guid)a[1]!));
        filamentHandlers.Handlers["ListAsync"] = _ => Task.FromResult<IReadOnlyList<Filament>>(_stock);
        filamentHandlers.Handlers["Add:SpoolBooking"] = a =>
        {
            _bookings.Add((SpoolBooking)a[0]!);
            return null;
        };
        return new PrintHistoryService(
            _jobs, library, filaments, new UsageBooker(filaments, TimeProvider.System), new FakeUser(user ?? _user),
            TimeProvider.System, new LogPrintValidator(), new UpdatePrintValidator());
    }

    private Spool NewSpool(decimal remaining, decimal? pricePerKilogram = null, string material = "PLA", string color = "#ff0000")
    {
        var filament = new Filament { OwnerId = _user, Material = material, ColorName = "Rot", ColorHex = color };
        var spool = new Spool
        {
            FilamentId = filament.Id,
            DiameterMm = 1.75m,
            WeightGrams = 1000,
            CreatedAtUtc = DateTime.UtcNow,
            PriceAmount = pricePerKilogram,
            PriceUnit = PriceUnit.Kilogram,
        };
        spool.SetRemaining(remaining, "Start", DateTime.UtcNow);
        filament.Spools.Add(spool);
        _stock.Add(filament);
        return spool;
    }

    private LibraryFile NewFile(string name, string path, ModelFormat format = ModelFormat.ThreeMf)
    {
        var file = new LibraryFile { OwnerId = _user, RootKey = "library", RelativePath = path, Format = format, SizeBytes = 1, Sha256 = "x", Name = name, CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow };
        _files.Add(file);
        return file;
    }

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

    [Fact]
    public async Task Copies_waste_and_extra_grams_count_into_the_debit_and_the_cost_comes_from_the_spool()
    {
        var spool = NewSpool(1000, pricePerKilogram: 20);
        var file = NewFile("Halter", "Halter.3mf");

        var job = await Service().LogAsync(
            file.Id,
            new LogPrintRequest(true, null, null, Copies: 3, WastePercent: 10, Lines: [new UsageLineRequest(1, "PLA", "#ff0000", spool.Id, 10, ExtraGrams: 2)]),
            Token);

        // 10 g × 3 × 1.10 + 2 g
        job.Usage.Single().BookedGrams.Should().Be(35m);
        spool.RemainingGrams.Should().Be(965m);
        job.Usage.Single().Cost.Should().Be(0.70m);
    }

    [Fact]
    public async Task The_stock_never_drops_below_zero()
    {
        var spool = NewSpool(5);
        var file = NewFile("Halter", "Halter.3mf");

        var job = await Service().LogAsync(file.Id, new LogPrintRequest(true, null, null, Lines: [new UsageLineRequest(1, "PLA", "", spool.Id, 20)]), Token);

        spool.RemainingGrams.Should().Be(0);
        job.Usage.Single().BookedGrams.Should().Be(5);
    }

    [Fact]
    public async Task Changing_a_print_gives_the_old_booking_back_and_books_the_new_one()
    {
        var spool = NewSpool(1000);
        var other = NewSpool(500);
        var file = NewFile("Halter", "Halter.3mf");
        var service = Service();
        var job = await service.LogAsync(file.Id, new LogPrintRequest(true, null, null, Lines: [new UsageLineRequest(1, "PLA", "", spool.Id, 100)]), Token);
        spool.RemainingGrams.Should().Be(900);

        await service.UpdateAsync(job.Id, new UpdatePrintRequest(true, "neu", 2, 0, [new UsageLineRequest(1, "PLA", "", other.Id, 100)]), Token);

        spool.RemainingGrams.Should().Be(1000);
        other.RemainingGrams.Should().Be(300);
        job.Copies.Should().Be(2);
    }

    [Fact]
    public async Task Deleting_a_print_gives_the_spool_back_what_was_booked()
    {
        var spool = NewSpool(1000);
        var file = NewFile("Halter", "Halter.3mf");
        var service = Service();
        var job = await service.LogAsync(file.Id, new LogPrintRequest(true, null, null, Lines: [new UsageLineRequest(1, "PLA", "", spool.Id, 100)]), Token);

        await service.DeleteAsync(job.Id, Token);

        spool.RemainingGrams.Should().Be(1000);
        _jobs.Jobs.Should().BeEmpty();
    }

    [Fact]
    public async Task A_print_of_the_printer_is_entered_once_and_finds_its_model_by_name()
    {
        var spool = NewSpool(1000);
        var file = NewFile("Halter", "Ordner/Halter.stl", ModelFormat.Stl);
        var print = new ReportedPrint(
            "Halter.gcode.3mf", "a|2026", true, DateTime.UtcNow.AddHours(-1), DateTime.UtcNow, 3600, string.Empty,
            [new UsageLineRequest(1, "PLA", "#ff0000", spool.Id, 26.4m, 8647m)]);
        var service = Service();

        var first = await service.RecordAsync(print, Token);
        var second = await service.RecordAsync(print, Token);

        second.Id.Should().Be(first.Id);
        _jobs.Jobs.Should().ContainSingle();
        first.FileId.Should().Be(file.Id);
        first.Source.Should().Be(PrintJobSource.Printer);
        spool.RemainingGrams.Should().BeApproximately(973.6m, 0.01m);
    }

    [Fact]
    public async Task A_print_without_a_known_model_stays_unassigned_until_it_is_assigned()
    {
        var file = NewFile("Halter", "Halter.3mf");
        var service = Service();
        var job = await service.RecordAsync(new ReportedPrint("Unbekannt", "b|1", true, null, DateTime.UtcNow, null, string.Empty, []), Token);

        job.FileId.Should().BeNull();
        (await service.ListUnassignedAsync(Token)).Should().ContainSingle();

        await service.AssignAsync(job.Id, file.Id, Token);

        job.FileId.Should().Be(file.Id);
    }

    [Fact]
    public async Task Spools_are_suggested_by_material_and_nearest_colour_opened_ones_first()
    {
        var red = NewSpool(300, color: "#ff0000");
        NewSpool(900, color: "#00ff00");
        NewSpool(500, material: "PETG", color: "#ff0000");

        var lines = await Service().SuggestSpoolsAsync([new UsageLineRequest(1, "PLA", "#ee1111", null, 5)], Token);

        lines.Single().SpoolId.Should().Be(red.Id);
    }

    [Fact]
    public async Task No_spool_is_suggested_when_only_other_colours_of_the_material_exist()
    {
        NewSpool(900, color: "#ffffff");
        NewSpool(900, color: "#00ff00");

        var lines = await Service().SuggestSpoolsAsync(
            [new UsageLineRequest(1, "PLA", "#222222", null, 5), new UsageLineRequest(2, "PLA", "", null, 5)], Token);

        lines[0].SpoolId.Should().BeNull();
        // Without a colour in the file the material alone decides.
        lines[1].SpoolId.Should().NotBeNull();
    }

    [Fact]
    public async Task The_report_sums_up_models_spools_months_and_cost()
    {
        var spool = NewSpool(1000, pricePerKilogram: 20);
        var file = NewFile("Halter", "Halter.3mf");
        var service = Service();
        await service.LogAsync(file.Id, new LogPrintRequest(true, null, null, Lines: [new UsageLineRequest(1, "PLA", "#ff0000", spool.Id, 50)]), Token);
        await service.LogAsync(file.Id, new LogPrintRequest(false, null, null, Lines: [new UsageLineRequest(1, "PLA", "#ff0000", spool.Id, 50)]), Token);

        var report = await service.ReportAsync(null, null, Token);

        report.Total.Should().Be(new UsageTotal(100, 2.00m, 2));
        report.Files.Should().ContainSingle().Which.Grams.Should().Be(100);
        report.Spools.Should().ContainSingle().Which.SpoolId.Should().Be(spool.Id);
        report.Months.Should().ContainSingle().Which.Prints.Should().Be(2);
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

        public Task<PrintJob?> FindByKeyAsync(Guid ownerId, string key, CancellationToken cancellationToken) =>
            Task.FromResult(Jobs.FirstOrDefault(j => j.OwnerId == ownerId && j.ExternalKey == key));

        public Task<IReadOnlyList<PrintJob>> ListInRangeAsync(Guid ownerId, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PrintJob>>([.. Jobs.Where(j => j.OwnerId == ownerId)]);

        public Task<IReadOnlyList<PrintJob>> ListUnassignedAsync(Guid ownerId, int count, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PrintJob>>([.. Jobs.Where(j => j.OwnerId == ownerId && j.FileId is null).Take(count)]);

        public void Add(PrintJob job) => Jobs.Add(job);

        public void Remove(PrintJob job) => Jobs.Remove(job);

        public Task SaveAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
