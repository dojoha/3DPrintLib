using FluentValidation;
using PrintLib.Application.Common;
using PrintLib.Domain.Filaments;

namespace PrintLib.Application.Filaments;

public sealed record Stock(IReadOnlyList<Filament> Filaments, int LowStockGrams);

public sealed class FilamentService(
    IFilamentRepository repository,
    ICurrentUser currentUser,
    TimeProvider time,
    IValidator<FilamentData> filamentValidator,
    IValidator<AddSpoolsRequest> spoolsValidator,
    IValidator<SpoolData> spoolValidator,
    IValidator<CorrectionRequest> correctionValidator)
{
    public const int MaximumPhotoBytes = 2 * 1024 * 1024;

    private Guid Owner => currentUser.Id;

    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public async Task<Stock> GetStockAsync(CancellationToken cancellationToken)
    {
        var settings = await repository.FindSettingsAsync(Owner, cancellationToken);
        return new Stock(
            await repository.ListAsync(Owner, cancellationToken),
            settings?.LowStockGrams ?? FilamentSettings.DefaultLowStockGrams);
    }

    public async Task SetThresholdAsync(FilamentSettingsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.LowStockGrams is < 0 or > 1_000_000)
        {
            throw new AppException(ErrorKind.Invalid, "thresholdInvalid", "Die Warnschwelle ist ungültig.");
        }

        var settings = await repository.FindSettingsAsync(Owner, cancellationToken);
        if (settings is null)
        {
            repository.Add(new FilamentSettings { UserId = Owner, LowStockGrams = request.LowStockGrams });
        }
        else
        {
            settings.LowStockGrams = request.LowStockGrams;
        }

        await repository.SaveAsync(cancellationToken);
    }

    public async Task<Filament> CreateAsync(CreateFilamentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await filamentValidator.ValidateAndThrowAsync(request.Filament, cancellationToken);
        if (request.Spools is not null)
        {
            await spoolsValidator.ValidateAndThrowAsync(request.Spools, cancellationToken);
        }

        await EnsureUniqueAsync(request.Filament, null, cancellationToken);
        var data = request.Filament;
        var filament = new Filament
        {
            OwnerId = Owner,
            Material = data.Material.Trim(),
            ColorName = data.ColorName.Trim(),
            ColorHex = data.ColorHex.ToLowerInvariant(),
            LowStockGrams = data.LowStockGrams,
            Notes = data.Notes ?? string.Empty,
        };
        repository.Add(filament);
        if (request.Spools is not null)
        {
            Add(filament, request.Spools);
        }

        await repository.SaveAsync(cancellationToken);
        return filament;
    }

    public async Task UpdateAsync(Guid id, FilamentData data, CancellationToken cancellationToken)
    {
        await filamentValidator.ValidateAndThrowAsync(data, cancellationToken);
        var filament = await GetAsync(id, cancellationToken);
        await EnsureUniqueAsync(data, id, cancellationToken);
        filament.Material = data.Material.Trim();
        filament.ColorName = data.ColorName.Trim();
        filament.ColorHex = data.ColorHex.ToLowerInvariant();
        filament.LowStockGrams = data.LowStockGrams;
        filament.Notes = data.Notes ?? string.Empty;
        await repository.SaveAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        repository.Remove(await GetAsync(id, cancellationToken));
        await repository.SaveAsync(cancellationToken);
    }

    public async Task AddSpoolsAsync(Guid filamentId, AddSpoolsRequest request, CancellationToken cancellationToken)
    {
        await spoolsValidator.ValidateAndThrowAsync(request, cancellationToken);
        Add(await GetAsync(filamentId, cancellationToken), request);
        await repository.SaveAsync(cancellationToken);
    }

    public async Task UpdateSpoolAsync(Guid spoolId, SpoolData data, CancellationToken cancellationToken)
    {
        await spoolValidator.ValidateAndThrowAsync(data, cancellationToken);
        var spool = await GetSpoolAsync(spoolId, cancellationToken);
        spool.DiameterMm = data.DiameterMm;
        spool.WeightGrams = data.WeightGrams;
        Apply(spool, data);
        await repository.SaveAsync(cancellationToken);
    }

    public async Task DeleteSpoolAsync(Guid spoolId, CancellationToken cancellationToken)
    {
        repository.Remove(await GetSpoolAsync(spoolId, cancellationToken));
        await repository.SaveAsync(cancellationToken);
    }

    /// <summary>Sets the remaining weight by hand, for example after weighing.</summary>
    public async Task CorrectAsync(Guid spoolId, CorrectionRequest request, CancellationToken cancellationToken)
    {
        await correctionValidator.ValidateAndThrowAsync(request, cancellationToken);
        var spool = await GetSpoolAsync(spoolId, cancellationToken);
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? "Manuelle Korrektur" : request.Reason.Trim();
        repository.Add(spool.SetRemaining(request.RemainingGrams, reason, UtcNow));
        await repository.SaveAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SpoolBooking>> ListBookingsAsync(Guid spoolId, CancellationToken cancellationToken)
    {
        await GetSpoolAsync(spoolId, cancellationToken);
        return await repository.ListBookingsAsync(spoolId, cancellationToken);
    }

    public async Task<string> SetPhotoAsync(Guid spoolId, byte[] jpeg, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(jpeg);
        if (jpeg.Length is < 4 or > MaximumPhotoBytes || jpeg[0] != 0xFF || jpeg[1] != 0xD8 || jpeg[2] != 0xFF)
        {
            throw new AppException(ErrorKind.Invalid, "photoInvalid", "Das Foto muss ein JPEG bis 2 MB sein.");
        }

        var spool = await GetSpoolAsync(spoolId, cancellationToken);
        if (await repository.FindPhotoAsync(spoolId, cancellationToken) is { } photo)
        {
            photo.Jpeg = jpeg;
        }
        else
        {
            repository.Add(new SpoolPhoto { SpoolId = spoolId, Jpeg = jpeg });
        }

        spool.PhotoVersion = Guid.NewGuid().ToString("N");
        await repository.SaveAsync(cancellationToken);
        return spool.PhotoVersion;
    }

    public async Task<byte[]> GetPhotoAsync(Guid spoolId, CancellationToken cancellationToken)
    {
        await GetSpoolAsync(spoolId, cancellationToken);
        return (await repository.FindPhotoAsync(spoolId, cancellationToken))?.Jpeg
            ?? throw new AppException(ErrorKind.NotFound, "photoMissing", "Zu dieser Spule gibt es kein Foto.");
    }

    public async Task DeletePhotoAsync(Guid spoolId, CancellationToken cancellationToken)
    {
        var spool = await GetSpoolAsync(spoolId, cancellationToken);
        if (await repository.FindPhotoAsync(spoolId, cancellationToken) is { } photo)
        {
            repository.Remove(photo);
        }

        spool.PhotoVersion = null;
        await repository.SaveAsync(cancellationToken);
    }

    private void Add(Filament filament, AddSpoolsRequest request)
    {
        var now = UtcNow;
        for (var i = 0; i < request.Count; i++)
        {
            var spool = new Spool
            {
                FilamentId = filament.Id,
                DiameterMm = request.Spool.DiameterMm,
                WeightGrams = request.Spool.WeightGrams,
                CreatedAtUtc = now,
            };
            Apply(spool, request.Spool);
            var booking = spool.SetRemaining(request.RemainingGrams ?? request.Spool.WeightGrams, "Angelegt", now);
            repository.Add(spool);
            repository.Add(booking);
        }
    }

    private static void Apply(Spool spool, SpoolData data)
    {
        spool.Manufacturer = data.Manufacturer?.Trim() ?? string.Empty;
        spool.ProductType = data.ProductType?.Trim() ?? string.Empty;
        spool.NozzleTemperature = data.NozzleTemperature;
        spool.BedTemperature = data.BedTemperature;
        spool.PriceAmount = data.PriceAmount;
        spool.PriceUnit = data.PriceUnit;
        spool.PurchasedOn = data.PurchasedOn;
        spool.Location = data.Location?.Trim() ?? string.Empty;
        spool.Comment = data.Comment ?? string.Empty;
    }

    /// <summary>Creates a filament per OrcaSlicer preset; kinds that exist already (material and name) are skipped.</summary>
    public async Task<OrcaImportResult> ImportOrcaAsync(
        IReadOnlyList<string> presets, IReadOnlyList<byte[]> archives, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(presets);
        ArgumentNullException.ThrowIfNull(archives);
        // A preset bundle of OrcaSlicer is a ZIP with one .json per preset.
        presets = [.. presets, .. archives.SelectMany(OrcaFilaments.ReadArchive)];
        var existing = await repository.ListAsync(Owner, cancellationToken);
        var known = existing.Select(f => (f.Material.ToUpperInvariant(), f.ColorName.ToUpperInvariant())).ToHashSet();
        var failed = new List<string>();
        var created = 0;
        var skipped = 0;
        foreach (var text in presets)
        {
            if (OrcaFilaments.Parse(text) is not { } preset)
            {
                failed.Add(text.Length > 40 ? text[..40] : text);
                continue;
            }

            if (!known.Add((preset.Material.ToUpperInvariant(), preset.Name.ToUpperInvariant())))
            {
                skipped++;
                continue;
            }

            repository.Add(new Filament
            {
                OwnerId = Owner,
                Material = preset.Material,
                ColorName = preset.Name,
                ColorHex = preset.ColorHex ?? "#808080",
            });
            created++;
        }

        await repository.SaveAsync(cancellationToken);
        return new OrcaImportResult(created, skipped, failed);
    }

    public async Task<(string FileName, string Json)> ExportOrcaAsync(Guid id, CancellationToken cancellationToken) =>
        OrcaFilaments.Export(await GetAsync(id, cancellationToken));

    public async Task<byte[]> ExportAllOrcaAsync(CancellationToken cancellationToken) =>
        OrcaFilaments.ExportAll(await repository.ListAsync(Owner, cancellationToken));

    private async Task EnsureUniqueAsync(FilamentData data, Guid? except, CancellationToken cancellationToken)
    {
        var existing = await repository.ListAsync(Owner, cancellationToken);
        if (existing.Any(f => f.Id != except
            && string.Equals(f.Material, data.Material.Trim(), StringComparison.OrdinalIgnoreCase)
            && string.Equals(f.ColorName, data.ColorName.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new AppException(ErrorKind.Conflict, "filamentExists", "Diese Sorte gibt es schon. Füge ihr eine Spule hinzu.");
        }
    }

    private async Task<Filament> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.FindAsync(Owner, id, cancellationToken)
        ?? throw new AppException(ErrorKind.NotFound, "filamentNotFound", "Sorte nicht gefunden.");

    private async Task<Spool> GetSpoolAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.FindSpoolAsync(Owner, id, cancellationToken)
        ?? throw new AppException(ErrorKind.NotFound, "spoolNotFound", "Spule nicht gefunden.");
}
