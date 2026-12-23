using FluentValidation;
using PrintLib.Application.Common;
using PrintLib.Application.Filaments;
using PrintLib.Application.Library;
using PrintLib.Domain.Library;
using PrintLib.Domain.Printing;

namespace PrintLib.Application.Printing;

/// <summary>How often a file was printed, and when for the last time.</summary>
public sealed record PrintSummary(int Printed, int Failed, DateTime? LastPrintedAtUtc);

/// <summary>The consumption of one filament of one piece.</summary>
public sealed record UsageLineRequest(
    int Slot,
    string? Material,
    string? ColorHex,
    Guid? SpoolId,
    decimal PerCopyGrams,
    decimal PerCopyMillimetres = 0,
    decimal ExtraGrams = 0,
    decimal? PerCopyCost = null,
    bool Deviates = false);

/// <param name="Succeeded">Whether the print worked.</param>
/// <param name="Date">The day of the print; today if left out.</param>
/// <param name="Copies">How many pieces were printed.</param>
/// <param name="WastePercent">Surcharge for waste on all lines.</param>
/// <param name="Lines">The filaments; the spools are debited. Without lines nothing is debited.</param>
public sealed record LogPrintRequest(
    bool Succeeded,
    string? Note,
    DateOnly? Date,
    int Copies = 1,
    decimal WastePercent = 0,
    IReadOnlyList<UsageLineRequest>? Lines = null);

public sealed record UpdatePrintRequest(
    bool Succeeded, string? Note, int Copies, decimal WastePercent, IReadOnlyList<UsageLineRequest> Lines);

/// <summary>A print the printer reported.</summary>
public sealed record ReportedPrint(
    string Name,
    string Key,
    bool Succeeded,
    DateTime? StartedAtUtc,
    DateTime FinishedAtUtc,
    int? PrintSeconds,
    string Note,
    IReadOnlyList<UsageLineRequest> Lines);

public sealed class LogPrintValidator : AbstractValidator<LogPrintRequest>
{
    public LogPrintValidator()
    {
        RuleFor(r => r.Note).MaximumLength(500);
        RuleFor(r => r.Date).Must(d => d is null || d.Value.Year >= 2000)
            .WithMessage("Das Datum ist ungültig.").WithErrorCode("dateInvalid");
        RuleFor(r => r.Copies).InclusiveBetween(1, 1000).WithErrorCode("copiesInvalid");
        RuleFor(r => r.WastePercent).InclusiveBetween(0, 100).WithErrorCode("wasteInvalid");
        RuleFor(r => r.Lines).Must(PrintLines.AreValid).WithMessage("Die Verbrauchsangaben sind ungültig.").WithErrorCode("usageInvalid");
    }
}

public sealed class UpdatePrintValidator : AbstractValidator<UpdatePrintRequest>
{
    public UpdatePrintValidator()
    {
        RuleFor(r => r.Note).MaximumLength(500);
        RuleFor(r => r.Copies).InclusiveBetween(1, 1000).WithErrorCode("copiesInvalid");
        RuleFor(r => r.WastePercent).InclusiveBetween(0, 100).WithErrorCode("wasteInvalid");
        RuleFor(r => r.Lines).Must(PrintLines.AreValid).WithMessage("Die Verbrauchsangaben sind ungültig.").WithErrorCode("usageInvalid");
    }
}

internal static class PrintLines
{
    private const decimal MaximumGrams = 100_000;

    public static bool AreValid(IReadOnlyList<UsageLineRequest>? lines) =>
        lines is null
        || (lines.Count <= 16
            && lines.Select(l => l.Slot).Distinct().Count() == lines.Count
            && lines.All(l => l.Slot is >= 1 and <= 16
                && l.PerCopyGrams is >= 0 and <= MaximumGrams
                && l.PerCopyMillimetres is >= 0 and <= 100_000_000
                && l.ExtraGrams is >= 0 and <= MaximumGrams
                && (l.PerCopyCost is null or (>= 0 and <= 1_000_000))
                && (l.Material?.Length ?? 0) <= 40
                && (l.ColorHex?.Length ?? 0) <= 9));
}

/// <summary>The prints of a model with their consumption; books the spools and gives the booking back.</summary>
public sealed class PrintHistoryService(
    IPrintJobRepository jobs,
    ILibraryRepository library,
    IFilamentRepository filaments,
    UsageBooker booker,
    ICurrentUser currentUser,
    TimeProvider time,
    IValidator<LogPrintRequest> validator,
    IValidator<UpdatePrintRequest> updateValidator)
{
    private const int ListedPrints = 100;

    private Guid Owner => currentUser.Id;

    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyDictionary<Guid, PrintSummary>> SummariesAsync(
        IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fileIds);
        if (fileIds.Count == 0)
        {
            return new Dictionary<Guid, PrintSummary>();
        }

        var finished = await jobs.ListFinishedAsync(Owner, fileIds, cancellationToken);
        return finished.GroupBy(p => p.FileId).ToDictionary(
            g => g.Key,
            g => new PrintSummary(
                g.Count(p => p.Status == PrintJobStatus.Printed),
                g.Count(p => p.Status == PrintJobStatus.Aborted),
                g.Where(p => p.Status == PrintJobStatus.Printed).Select(p => (DateTime?)p.AtUtc).Max()));
    }

    public async Task<IReadOnlyList<PrintJob>> ListAsync(Guid fileId, CancellationToken cancellationToken)
    {
        await EnsureFileAsync(fileId, cancellationToken);
        return await jobs.ListByFileAsync(Owner, fileId, ListedPrints, cancellationToken);
    }

    public Task<IReadOnlyList<PrintJob>> ListUnassignedAsync(CancellationToken cancellationToken) =>
        jobs.ListUnassignedAsync(Owner, ListedPrints, cancellationToken);

    /// <summary>"Printed it": notes a print of the model and debits the chosen spools.</summary>
    public async Task<PrintJob> LogAsync(Guid fileId, LogPrintRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var file = await EnsureFileAsync(fileId, cancellationToken);
        var today = DateOnly.FromDateTime(UtcNow);
        if (request.Date is { } date && date > today.AddDays(1))
        {
            throw new AppException(ErrorKind.Invalid, "dateFuture", "Das Datum liegt in der Zukunft.");
        }

        var day = request.Date ?? today;
        // Today keeps the real time, so that several entries of one day stay in order.
        var at = day == today ? UtcNow : day.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);
        var job = new PrintJob
        {
            OwnerId = Owner,
            FileId = file.Id,
            ProjectName = file.Name,
            Status = request.Succeeded ? PrintJobStatus.Printed : PrintJobStatus.Aborted,
            CreatedAtUtc = at,
            FinishedAtUtc = at,
            Copies = request.Copies,
            WastePercent = request.WastePercent,
            Note = request.Note?.Trim() ?? string.Empty,
        };
        await SetLinesAsync(job, request.Lines ?? [], cancellationToken);
        await booker.BookAsync(job, cancellationToken);
        jobs.Add(job);
        await jobs.SaveAsync(cancellationToken);
        return job;
    }

    /// <summary>
    /// Enters a print of the printer. Reported twice (same key), it is entered once. Without a matching model
    /// the print is "unassigned" and can be assigned later.
    /// </summary>
    public async Task<PrintJob> RecordAsync(ReportedPrint print, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(print);
        if (await jobs.FindByKeyAsync(Owner, print.Key, cancellationToken) is { } known)
        {
            return known;
        }

        if (!PrintLines.AreValid(print.Lines))
        {
            throw new AppException(ErrorKind.Invalid, "usageInvalid", "Die Verbrauchsangaben sind ungültig.");
        }

        var file = await FindModelAsync(print.Name, cancellationToken);
        var name = print.Name.Length > 200 ? print.Name[..200] : print.Name;
        var job = new PrintJob
        {
            OwnerId = Owner,
            FileId = file?.Id,
            ProjectName = file?.Name ?? name,
            Status = print.Succeeded ? PrintJobStatus.Printed : PrintJobStatus.Aborted,
            Source = PrintJobSource.Printer,
            CreatedAtUtc = print.StartedAtUtc ?? print.FinishedAtUtc,
            StartedAtUtc = print.StartedAtUtc,
            FinishedAtUtc = print.FinishedAtUtc,
            PrintTimeSeconds = print.PrintSeconds,
            Note = print.Note.Length > 500 ? print.Note[..500] : print.Note,
            ExternalKey = print.Key.Length > 250 ? print.Key[..250] : print.Key,
        };
        await SetLinesAsync(job, print.Lines, cancellationToken);
        await booker.BookAsync(job, cancellationToken);
        jobs.Add(job);
        await jobs.SaveAsync(cancellationToken);
        return job;
    }

    /// <summary>Changes a print; the spools get the old booking back and are debited anew.</summary>
    public async Task<PrintJob> UpdateAsync(Guid id, UpdatePrintRequest request, CancellationToken cancellationToken)
    {
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);
        var job = await GetAsync(id, cancellationToken);
        await booker.RevertAsync(job, cancellationToken);
        job.Status = request.Succeeded ? PrintJobStatus.Printed : PrintJobStatus.Aborted;
        job.Note = request.Note?.Trim() ?? string.Empty;
        job.Copies = request.Copies;
        job.WastePercent = request.WastePercent;
        await SetLinesAsync(job, request.Lines, cancellationToken);
        await booker.BookAsync(job, cancellationToken);
        await jobs.SaveAsync(cancellationToken);
        return job;
    }

    /// <summary>Gives an unassigned print to a model (or takes it away with null).</summary>
    public async Task AssignAsync(Guid id, Guid? fileId, CancellationToken cancellationToken)
    {
        var job = await GetAsync(id, cancellationToken);
        if (fileId is { } value)
        {
            await EnsureFileAsync(value, cancellationToken);
        }

        job.FileId = fileId;
        await jobs.SaveAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var job = await GetAsync(id, cancellationToken);
        await booker.RevertAsync(job, cancellationToken);
        jobs.Remove(job);
        await jobs.SaveAsync(cancellationToken);
    }

    /// <summary>The prints from <paramref name="fromUtc"/> up to <paramref name="toUtc"/>, summed up.</summary>
    public async Task<UsageReport> ReportAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken) =>
        UsageReport.Of(await jobs.ListInRangeAsync(Owner, fromUtc, toUtc, cancellationToken));

    /// <summary>The spools for a list of filaments as the slicer names them: material and colour.</summary>
    public async Task<IReadOnlyList<UsageLineRequest>> SuggestSpoolsAsync(
        IReadOnlyList<UsageLineRequest> lines, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var stock = await filaments.ListAsync(Owner, cancellationToken);
        return [.. lines.Select(l => l.SpoolId is null && !string.IsNullOrEmpty(l.Material)
            ? l with { SpoolId = UsageBooker.Suggest(stock, l.Material, l.ColorHex ?? string.Empty)?.Id }
            : l)];
    }

    private async Task SetLinesAsync(PrintJob job, IReadOnlyList<UsageLineRequest> lines, CancellationToken cancellationToken)
    {
        // Existing lines keep their identity per slot; the others go.
        var wantedSlots = lines.Select(l => l.Slot).ToHashSet();
        job.Usage.RemoveAll(u => !wantedSlots.Contains(u.Slot));
        foreach (var request in lines)
        {
            if (request.SpoolId is { } spoolId && await filaments.FindSpoolAsync(Owner, spoolId, cancellationToken) is null)
            {
                throw new AppException(ErrorKind.NotFound, "spoolNotFound", "Spule nicht gefunden.");
            }

            var line = job.Usage.FirstOrDefault(u => u.Slot == request.Slot);
            if (line is null)
            {
                line = new PrintUsage { JobId = job.Id, Slot = request.Slot };
                job.Usage.Add(line);
            }

            line.Material = request.Material?.Trim() ?? string.Empty;
            line.ColorHex = request.ColorHex?.Trim() ?? string.Empty;
            line.SpoolId = request.SpoolId;
            line.PerCopyGrams = request.PerCopyGrams;
            line.PerCopyMillimetres = request.PerCopyMillimetres;
            line.ExtraGrams = request.ExtraGrams;
            line.PerCopyCost = request.PerCopyCost;
            line.Deviates = request.Deviates;
        }
    }

    private async Task<LibraryFile?> FindModelAsync(string name, CancellationToken cancellationToken)
    {
        var stem = Stem(name);
        if (stem.Length == 0)
        {
            return null;
        }

        var found = await library.SearchAsync(Owner, new FileQuery(Search: stem, PageSize: 50), null, cancellationToken);
        var matches = found.Items.Where(f =>
            string.Equals(Stem(f.Name), stem, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Stem(f.RelativePath[(f.RelativePath.LastIndexOf('/') + 1)..]), stem, StringComparison.OrdinalIgnoreCase)).ToList();
        return matches.FirstOrDefault(f => f.Format is not (ModelFormat.Gcode or ModelFormat.Scad)) ?? matches.FirstOrDefault();
    }

    /// <summary>"Teil.gcode.3mf", "Teil.3mf" and "Teil" all give "Teil".</summary>
    internal static string Stem(string name)
    {
        var text = name.Trim();
        foreach (var extension in new[] { ".3mf", ".gcode", ".stl" })
        {
            if (text.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                text = text[..^extension.Length];
            }
        }

        return text.Trim();
    }

    private async Task<PrintJob> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await jobs.FindAsync(Owner, id, cancellationToken)
        ?? throw new AppException(ErrorKind.NotFound, "printNotFound", "Der Eintrag wurde nicht gefunden.");

    private async Task<LibraryFile> EnsureFileAsync(Guid fileId, CancellationToken cancellationToken) =>
        await library.FindAsync(Owner, fileId, cancellationToken)
        ?? throw new AppException(ErrorKind.NotFound, "fileNotFound", "Datei nicht gefunden.");
}
