namespace PrintLib.Application.Gcode;

/// <summary>Consumption of one filament (slot, counted from 1) of a G-code file, from the slicer and from counting the moves.</summary>
public sealed record FilamentUsage(
    int Slot,
    string Type,
    string ColorHex,
    decimal? Density,
    decimal? Diameter,
    decimal? FooterMillimetres,
    decimal? FooterCubicCentimetres,
    decimal? FooterGrams,
    decimal? FooterCost,
    decimal ComputedMillimetres,
    decimal ComputedMillimetresWithPrime,
    IReadOnlyDictionary<string, decimal> Features)
{
    private const decimal Pi = 3.14159265358979m;

    /// <summary>Weight of the printed material in grams from the length, if diameter and density are known.</summary>
    public decimal? ComputedGrams => Grams(ComputedMillimetres);

    public decimal? ComputedGramsWithPrime => Grams(ComputedMillimetresWithPrime);

    /// <summary>The slicer's length wins; the count is the fallback.</summary>
    public decimal Millimetres => FooterMillimetres ?? ComputedMillimetres;

    public decimal? BestGrams => FooterGrams ?? ComputedGrams;

    /// <summary>The slicer and the count differ by more than <see cref="GcodeUsageReader.DeviationPercent"/> percent.</summary>
    public bool Deviates =>
        FooterMillimetres is > 0 and var footer
        && ComputedMillimetres > 0
        && Math.Abs(ComputedMillimetres - footer) / footer * 100 > GcodeUsageReader.DeviationPercent;

    private decimal? Grams(decimal millimetres) =>
        Diameter is > 0 and var diameter && Density is > 0 and var density
            ? millimetres * Pi * (diameter / 2) * (diameter / 2) / 1000 * density
            : null;
}

public sealed record GcodeUsageReport(
    IReadOnlyList<FilamentUsage> Filaments,
    int? PrintSeconds,
    int? Layers,
    bool HasFooter);
