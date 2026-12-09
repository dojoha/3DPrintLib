using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using PrintLib.Application.Common;
using PrintLib.Application.Filaments;
using PrintLib.Application.Library;
using PrintLib.Domain.Filaments;
using PrintLib.Domain.Library;
using PrintLib.Domain.Printing;

namespace PrintLib.Application.Printing;

public sealed record SliceFilament(int Slot, decimal? Grams, decimal? Millimetres);

/// <summary>Sent by the helper after slicing.</summary>
public sealed record SliceReport(string JobName, IReadOnlyList<SliceFilament> Filaments, int? PrintTimeSeconds);

public sealed class PrintJobService(
    IPrintJobRepository jobs,
    ILibraryRepository library,
    IFilamentRepository filaments,
    IFileStorage storage,
    IProjectReader projects,
    ConsumptionBooker booker,
    IOptions<PrintingOptions> options,
    TimeProvider time)
{
    private const int MaximumSlots = 64;
    private const int ListedJobs = 200;

    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public Task<IReadOnlyList<PrintJob>> ListAsync(Guid owner, CancellationToken cancellationToken) =>
        jobs.ListAsync(owner, ListedJobs, cancellationToken);

    /// <summary>Creates the job of "open in slicer" and suggests a spool for every filament.</summary>
    public async Task<PrintJob> OpenAsync(Guid owner, Guid fileId, CancellationToken cancellationToken)
    {
        var file = await GetProjectAsync(owner, fileId, cancellationToken);
        await using var content = storage.OpenRead(file.RootKey, file.RelativePath)
            ?? throw new AppException(ErrorKind.NotFound, "fileGone", "Die Datei ist nicht mehr vorhanden.");

        var job = new PrintJob
        {
            OwnerId = owner,
            FileId = file.Id,
            ProjectName = file.Name,
            Code = JobCode.Create(),
            CreatedAtUtc = UtcNow,
        };
        var stock = await filaments.ListAsync(owner, cancellationToken);
        var number = 0;
        foreach (var filament in projects.ReadFilaments(content).Take(MaximumSlots))
        {
            job.Slots.Add(new PrintJobSlot
            {
                JobId = job.Id,
                Slot = ++number,
                Material = filament.Material,
                ColorHex = filament.ColorHex,
                SpoolId = Suggest(stock, filament)?.Id,
            });
        }

        jobs.Add(job);
        await jobs.SaveAsync(cancellationToken);
        return job;
    }

    public async Task<LibraryFile> GetProjectAsync(Guid owner, Guid fileId, CancellationToken cancellationToken)
    {
        var file = await library.FindAsync(owner, fileId, cancellationToken)
            ?? throw new AppException(ErrorKind.NotFound, "fileNotFound", "Datei nicht gefunden.");
        return file.Format == ModelFormat.ThreeMf
            ? file
            : throw new AppException(ErrorKind.Invalid, "orcaOnly3mf", "In OrcaSlicer öffnen geht nur mit 3MF-Projekten.");
    }

    public async Task AssignAsync(Guid owner, Guid jobId, int number, Guid? spoolId, CancellationToken cancellationToken)
    {
        var job = await GetAsync(owner, jobId, cancellationToken);
        if (job.IsBooked)
        {
            throw new AppException(ErrorKind.Conflict, "jobBooked", "Der Job ist gebucht. Nimm zuerst die Buchung zurück.");
        }

        var slot = job.Slots.FirstOrDefault(s => s.Slot == number)
            ?? throw new AppException(ErrorKind.NotFound, "slotUnknown", "Diesen Slot gibt es nicht.");
        if (spoolId is { } id && await filaments.FindSpoolAsync(owner, id, cancellationToken) is null)
        {
            throw new AppException(ErrorKind.NotFound, "spoolNotFound", "Spule nicht gefunden.");
        }

        slot.SpoolId = spoolId;
        await jobs.SaveAsync(cancellationToken);
    }

    /// <summary>Booking by hand: the printer was not watched, or the user was asked.</summary>
    public async Task BookAsync(Guid owner, Guid jobId, int percent, CancellationToken cancellationToken)
    {
        if (percent is < 0 or > 100)
        {
            throw new AppException(ErrorKind.Invalid, "shareRange", "Der Anteil muss zwischen 0 und 100 liegen.");
        }

        var job = await GetAsync(owner, jobId, cancellationToken);
        if (job.IsBooked)
        {
            throw new AppException(ErrorKind.Conflict, "jobAlreadyBooked", "Der Job ist schon gebucht.");
        }

        if (!job.HasPlan)
        {
            throw new AppException(ErrorKind.Invalid, "noUsage", "Für den Job ist noch kein Verbrauch gemeldet.");
        }

        await booker.BookAsync(job, percent, percent == 100 ? PrintJobStatus.Printed : PrintJobStatus.Aborted, cancellationToken);
        await jobs.SaveAsync(cancellationToken);
    }

    public async Task RevertAsync(Guid owner, Guid jobId, CancellationToken cancellationToken)
    {
        var job = await GetAsync(owner, jobId, cancellationToken);
        await booker.RevertAsync(job, cancellationToken);
        await jobs.SaveAsync(cancellationToken);
    }

    /// <summary>Removing a booked job keeps the stock as it is.</summary>
    public async Task DeleteAsync(Guid owner, Guid jobId, CancellationToken cancellationToken)
    {
        jobs.Remove(await GetAsync(owner, jobId, cancellationToken));
        await jobs.SaveAsync(cancellationToken);
    }

    /// <summary>Stores the planned consumption. The stock is not touched. Repeating it changes nothing more.</summary>
    public async Task<PrintJob> ReportSliceAsync(Guid owner, SliceReport report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (string.IsNullOrWhiteSpace(report.JobName) || report.Filaments is null || report.Filaments.Count > MaximumSlots
            || report.Filaments.Any(f => f.Slot is < 1 or > MaximumSlots || f.Grams is < 0 or > 100_000
                || f.Millimetres is < 0 or > 100_000_000))
        {
            throw new AppException(ErrorKind.Invalid, "reportInvalid", "Die Meldung ist ungültig.");
        }

        var code = JobCode.Find(report.JobName, options.Value.NamePattern);
        var job = (code is null
                ? await jobs.FindByNameAsync(owner, JobCode.ProjectName(report.JobName), cancellationToken)
                : await jobs.FindByCodeAsync(owner, code, cancellationToken))
            ?? throw new AppException(ErrorKind.NotFound, "noJobMatches", $"Kein Druckjob passt zu '{report.JobName}'.", new { name = report.JobName });

        if (job.IsBooked || job.Status == PrintJobStatus.Reverted)
        {
            // The finished job stays as it is; slicing again plans the next print.
            job = PrinterMonitor.Repeat(job, UtcNow);
            jobs.Add(job);
        }

        foreach (var slot in job.Slots)
        {
            slot.PlannedGrams = null;
            slot.PlannedMillimetres = null;
        }

        var added = new List<PrintJobSlot>();
        foreach (var filament in report.Filaments)
        {
            var slot = job.Slots.FirstOrDefault(s => s.Slot == filament.Slot);
            if (slot is null)
            {
                // The filament was added in the slicer.
                slot = new PrintJobSlot { JobId = job.Id, Slot = filament.Slot };
                job.Slots.Add(slot);
                added.Add(slot);
            }

            slot.PlannedGrams = filament.Grams is { } grams ? Math.Round(grams, 2) : null;
            slot.PlannedMillimetres = filament.Millimetres is { } length ? Math.Round(length, 2) : null;
        }

        added.ForEach(jobs.Add);
        job.PrintTimeSeconds = report.PrintTimeSeconds;
        job.SlicedAtUtc = UtcNow;
        if (job.Status is PrintJobStatus.Opened or PrintJobStatus.Sliced)
        {
            job.Status = PrintJobStatus.Sliced;
        }

        job.Warning = job.HasPlan ? string.Empty : JobWarning.Encode([JobWarning.Of("noGrams")]);
        await jobs.SaveAsync(cancellationToken);
        return job;
    }

    /// <summary>A new token for the helper; the previous one stops working.</summary>
    public async Task<string> CreateTokenAsync(Guid owner, CancellationToken cancellationToken)
    {
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var stored = await jobs.FindTokenAsync(owner, cancellationToken);
        if (stored is null)
        {
            jobs.Add(new SlicerToken { UserId = owner, TokenHash = Hash(token), CreatedAtUtc = UtcNow });
        }
        else
        {
            stored.TokenHash = Hash(token);
            stored.CreatedAtUtc = UtcNow;
        }

        await jobs.SaveAsync(cancellationToken);
        return token;
    }

    public async Task<Guid?> FindOwnerAsync(string? token, CancellationToken cancellationToken) =>
        string.IsNullOrEmpty(token) || token.Length > 200
            ? null
            : (await jobs.FindTokenByHashAsync(Hash(token), cancellationToken))?.UserId;

    /// <summary>Same material, then the closest colour; of that kind the spool that is already used most.</summary>
    internal static Spool? Suggest(IReadOnlyList<Filament> stock, ProjectFilament wanted) =>
        stock.Where(f => string.Equals(f.Material, wanted.Material, StringComparison.OrdinalIgnoreCase)
                && f.Spools.Any(s => s.RemainingGrams > 0))
            .OrderBy(f => Distance(f.ColorHex, wanted.ColorHex))
            .FirstOrDefault()?
            .Spools.Where(s => s.RemainingGrams > 0)
            .OrderBy(s => s.RemainingGrams)
            .First();

    private static int Distance(string first, string second)
    {
        static int[] Parts(string hex) => hex.Length >= 7 && hex[0] == '#'
            ? [Convert.ToInt32(hex.Substring(1, 2), 16), Convert.ToInt32(hex.Substring(3, 2), 16), Convert.ToInt32(hex.Substring(5, 2), 16)]
            : [128, 128, 128];

        return Parts(first).Zip(Parts(second), (a, b) => (a - b) * (a - b)).Sum();
    }

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private async Task<PrintJob> GetAsync(Guid owner, Guid id, CancellationToken cancellationToken) =>
        await jobs.FindAsync(owner, id, cancellationToken)
        ?? throw new AppException(ErrorKind.NotFound, "jobNotFound", "Druckjob nicht gefunden.");
}
