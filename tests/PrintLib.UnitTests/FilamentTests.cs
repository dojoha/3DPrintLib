using PrintLib.Application.Common;
using PrintLib.Application.Filaments;
using PrintLib.Domain.Filaments;

namespace PrintLib.UnitTests;

public sealed class FilamentTests : ICurrentUser
{
    private readonly FakeFilamentRepository _repository = new();
    private readonly FilamentService _service;

    public FilamentTests() => _service = new FilamentService(
        _repository, this, new ManualTime(), new FilamentDataValidator(), new AddSpoolsValidator(),
        new SpoolDataValidator(), new CorrectionValidator());

    public Guid Id { get; } = Guid.NewGuid();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static SpoolData Data(decimal? price = null, PriceUnit unit = PriceUnit.Spool, decimal weight = 1000) =>
        new("Hersteller", "Matt", 1.75m, 215, 60, weight, price, unit, null, "Regal", null);

    private Task<Filament> Create(int spools) => _service.CreateAsync(
        new CreateFilamentRequest(
            new FilamentData("PLA", "Schwarz", "#000000", null, null), new AddSpoolsRequest(Data(), spools, null)),
        Ct);

    [Fact]
    public async Task SumsTheRemainingWeightOfAllSpools()
    {
        var filament = await Create(3);

        filament.Spools.Should().HaveCount(3);
        filament.RemainingGrams.Should().Be(3000);
    }

    [Fact]
    public async Task RecordsEveryCorrection()
    {
        var spool = (await Create(1)).Spools[0];

        await _service.CorrectAsync(spool.Id, new CorrectionRequest(640.5m, "gewogen"), Ct);

        spool.RemainingGrams.Should().Be(640.5m);
        (await _service.ListBookingsAsync(spool.Id, Ct)).Select(b => (b.ChangeGrams, b.Reason))
            .Should().Equal((-359.5m, "gewogen"), (1000m, "Angelegt"));
    }

    [Fact]
    public async Task WarnsWhenTheSumFallsBelowTheThreshold()
    {
        var filament = await Create(2);
        await _service.CorrectAsync(filament.Spools[0].Id, new CorrectionRequest(0, null), Ct);
        filament.IsLow(200).Should().BeFalse("the second spool is full");

        await _service.CorrectAsync(filament.Spools[1].Id, new CorrectionRequest(199, null), Ct);

        filament.IsLow(200).Should().BeTrue();
        filament.LowStockGrams = 100;
        filament.IsLow(200).Should().BeFalse("the kind has its own threshold");
    }

    [Theory]
    [InlineData(PriceUnit.Spool, 15, 20)]
    [InlineData(PriceUnit.Gram, 0.02, 20)]
    [InlineData(PriceUnit.HundredGrams, 2, 20)]
    [InlineData(PriceUnit.Kilogram, 20, 20)]
    public async Task ConvertsEveryPriceUnitToAKilogramPrice(PriceUnit unit, double price, double perKilogram)
    {
        var filament = await _service.CreateAsync(
            new CreateFilamentRequest(
                new FilamentData("PETG", "Rot", "#ff0000", null, null),
                new AddSpoolsRequest(Data((decimal)price, unit, weight: 750), 1, null)),
            Ct);

        filament.Spools[0].PricePerKilogram.Should().Be((decimal)perKilogram);
    }

    [Fact]
    public async Task KeepsOneEntryPerMaterialAndColour()
    {
        await Create(1);

        var act = () => Create(1);

        (await act.Should().ThrowAsync<AppException>()).Which.Kind.Should().Be(ErrorKind.Conflict);
    }
}
