using FluentValidation;
using PrintLib.Domain.Filaments;

namespace PrintLib.Application.Filaments;

public sealed record FilamentData(string Material, string ColorName, string ColorHex, int? LowStockGrams, string? Notes);

public sealed record SpoolData(
    string? Manufacturer,
    string? ProductType,
    decimal DiameterMm,
    int? NozzleTemperature,
    int? BedTemperature,
    decimal WeightGrams,
    decimal? PriceAmount,
    PriceUnit PriceUnit,
    DateOnly? PurchasedOn,
    string? Location,
    string? Comment);

/// <param name="RemainingGrams">For opened spools; null means full.</param>
public sealed record AddSpoolsRequest(SpoolData Spool, int Count, decimal? RemainingGrams);

public sealed record CreateFilamentRequest(FilamentData Filament, AddSpoolsRequest? Spools);

public sealed record CorrectionRequest(decimal RemainingGrams, string? Reason);

public sealed record FilamentSettingsRequest(int LowStockGrams);

public sealed class FilamentDataValidator : AbstractValidator<FilamentData>
{
    public FilamentDataValidator()
    {
        RuleFor(r => r.Material).NotEmpty().MaximumLength(50);
        RuleFor(r => r.ColorName).NotEmpty().MaximumLength(50);
        RuleFor(r => r.ColorHex).NotNull().Matches("^#[0-9a-fA-F]{6}$").WithMessage("Farbwert in der Form #rrggbb.").WithErrorCode("colorHex");
        RuleFor(r => r.LowStockGrams).InclusiveBetween(0, 1_000_000);
        RuleFor(r => r.Notes).MaximumLength(10_000);
    }
}

public sealed class SpoolDataValidator : AbstractValidator<SpoolData>
{
    public SpoolDataValidator()
    {
        RuleFor(r => r.Manufacturer).MaximumLength(100);
        RuleFor(r => r.ProductType).MaximumLength(100);
        RuleFor(r => r.DiameterMm).Must(d => d is 1.75m or 2.85m).WithMessage("Der Durchmesser ist 1,75 oder 2,85 mm.").WithErrorCode("diameter");
        RuleFor(r => r.NozzleTemperature).InclusiveBetween(0, 500);
        RuleFor(r => r.BedTemperature).InclusiveBetween(0, 200);
        RuleFor(r => r.WeightGrams).InclusiveBetween(1, 100_000);
        RuleFor(r => r.PriceAmount).InclusiveBetween(0, 100_000);
        RuleFor(r => r.PriceUnit).IsInEnum();
        RuleFor(r => r.Location).MaximumLength(100);
        RuleFor(r => r.Comment).MaximumLength(10_000);
    }
}

public sealed class AddSpoolsValidator : AbstractValidator<AddSpoolsRequest>
{
    public AddSpoolsValidator()
    {
        RuleFor(r => r.Spool).NotNull().SetValidator(new SpoolDataValidator());
        RuleFor(r => r.Count).InclusiveBetween(1, 50);
        RuleFor(r => r.RemainingGrams).InclusiveBetween(0, 100_000);
    }
}

public sealed class CorrectionValidator : AbstractValidator<CorrectionRequest>
{
    public CorrectionValidator()
    {
        RuleFor(r => r.RemainingGrams).InclusiveBetween(0, 100_000);
        RuleFor(r => r.Reason).MaximumLength(200);
    }
}
