using Microsoft.AspNetCore.Mvc;
using PrintLib.Application.Filaments;
using PrintLib.Domain.Filaments;

namespace PrintLib.Api.Controllers;

public sealed record SpoolDto(
    Guid Id,
    string Manufacturer,
    string ProductType,
    decimal DiameterMm,
    int? NozzleTemperature,
    int? BedTemperature,
    decimal WeightGrams,
    decimal RemainingGrams,
    decimal? PriceAmount,
    PriceUnit PriceUnit,
    decimal? PricePerKilogram,
    DateOnly? PurchasedOn,
    string Location,
    string Comment,
    string? PhotoVersion)
{
    public static SpoolDto From(Spool s) => new(
        s.Id, s.Manufacturer, s.ProductType, s.DiameterMm, s.NozzleTemperature, s.BedTemperature, s.WeightGrams,
        s.RemainingGrams, s.PriceAmount, s.PriceUnit, s.PricePerKilogram, s.PurchasedOn, s.Location, s.Comment,
        s.PhotoVersion);
}

public sealed record FilamentDto(
    Guid Id,
    string Material,
    string ColorName,
    string ColorHex,
    int? LowStockGrams,
    string Notes,
    decimal RemainingGrams,
    bool IsLow,
    IReadOnlyList<SpoolDto> Spools)
{
    public static FilamentDto From(Filament f, int threshold) => new(
        f.Id, f.Material, f.ColorName, f.ColorHex, f.LowStockGrams, f.Notes, f.RemainingGrams, f.IsLow(threshold),
        [.. f.Spools.Select(SpoolDto.From)]);
}

public sealed record StockDto(int LowStockGrams, IReadOnlyList<FilamentDto> Filaments);

public sealed record BookingDto(Guid Id, decimal ChangeGrams, decimal RemainingGrams, string Reason, DateTime CreatedAtUtc);

public sealed record PhotoDto(string Version);

/// <param name="Presets">The contents of exported OrcaSlicer filament presets (.json).</param>
/// <param name="Archives">Exported preset bundles (.zip), as base64.</param>
public sealed record OrcaImportRequest(IReadOnlyList<string> Presets, IReadOnlyList<string>? Archives);

[ApiController]
[Route("api/filaments")]
public sealed class FilamentsController(FilamentService filaments) : ControllerBase
{
    [HttpGet]
    public async Task<StockDto> List(CancellationToken cancellationToken)
    {
        var stock = await filaments.GetStockAsync(cancellationToken);
        return new StockDto(stock.LowStockGrams, [.. stock.Filaments.Select(f => FilamentDto.From(f, stock.LowStockGrams))]);
    }

    /// <summary>All filaments as OrcaSlicer presets in one archive.</summary>
    [HttpGet("orca")]
    public async Task<IActionResult> OrcaAll(CancellationToken cancellationToken) =>
        File(await filaments.ExportAllOrcaAsync(cancellationToken), "application/zip", "printlib-filaments.zip");

    [HttpGet("{id:guid}/orca")]
    public async Task<IActionResult> Orca(Guid id, CancellationToken cancellationToken)
    {
        var (name, json) = await filaments.ExportOrcaAsync(id, cancellationToken);
        return File(System.Text.Encoding.UTF8.GetBytes(json), "application/json", name);
    }

    [HttpPost("orca")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public Task<OrcaImportResult> ImportOrca(OrcaImportRequest request, CancellationToken cancellationToken) =>
        filaments.ImportOrcaAsync(request.Presets, [.. (request.Archives ?? []).Select(Convert.FromBase64String)], cancellationToken);

    [HttpPut("settings")]
    public async Task<IActionResult> Settings(FilamentSettingsRequest request, CancellationToken cancellationToken)
    {
        await filaments.SetThresholdAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateFilamentRequest request, CancellationToken cancellationToken)
    {
        var filament = await filaments.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { filament.Id });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, FilamentData data, CancellationToken cancellationToken)
    {
        await filaments.UpdateAsync(id, data, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await filaments.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/spools")]
    public async Task<IActionResult> AddSpools(Guid id, AddSpoolsRequest request, CancellationToken cancellationToken)
    {
        await filaments.AddSpoolsAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPut("spools/{spoolId:guid}")]
    public async Task<IActionResult> UpdateSpool(Guid spoolId, SpoolData data, CancellationToken cancellationToken)
    {
        await filaments.UpdateSpoolAsync(spoolId, data, cancellationToken);
        return NoContent();
    }

    [HttpDelete("spools/{spoolId:guid}")]
    public async Task<IActionResult> DeleteSpool(Guid spoolId, CancellationToken cancellationToken)
    {
        await filaments.DeleteSpoolAsync(spoolId, cancellationToken);
        return NoContent();
    }

    [HttpPost("spools/{spoolId:guid}/correction")]
    public async Task<IActionResult> Correct(Guid spoolId, CorrectionRequest request, CancellationToken cancellationToken)
    {
        await filaments.CorrectAsync(spoolId, request, cancellationToken);
        return NoContent();
    }

    [HttpGet("spools/{spoolId:guid}/bookings")]
    public async Task<IEnumerable<BookingDto>> Bookings(Guid spoolId, CancellationToken cancellationToken) =>
        (await filaments.ListBookingsAsync(spoolId, cancellationToken)).Select(b =>
            new BookingDto(b.Id, b.ChangeGrams, b.RemainingGrams, b.Reason, b.CreatedAtUtc));

    [HttpPut("spools/{spoolId:guid}/photo")]
    [Consumes("image/jpeg")]
    [RequestSizeLimit(FilamentService.MaximumPhotoBytes)]
    public async Task<PhotoDto> SetPhoto(Guid spoolId, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        return new PhotoDto(await filaments.SetPhotoAsync(spoolId, buffer.ToArray(), cancellationToken));
    }

    [HttpGet("spools/{spoolId:guid}/photo")]
    public async Task<IActionResult> Photo(Guid spoolId, CancellationToken cancellationToken)
    {
        var jpeg = await filaments.GetPhotoAsync(spoolId, cancellationToken);
        Response.Headers.XContentTypeOptions = "nosniff";

        // The address carries the version of the photo.
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(jpeg, "image/jpeg");
    }

    [HttpDelete("spools/{spoolId:guid}/photo")]
    public async Task<IActionResult> DeletePhoto(Guid spoolId, CancellationToken cancellationToken)
    {
        await filaments.DeletePhotoAsync(spoolId, cancellationToken);
        return NoContent();
    }
}
