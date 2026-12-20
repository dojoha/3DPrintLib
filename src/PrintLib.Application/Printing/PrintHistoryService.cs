using FluentValidation;
using PrintLib.Application.Common;
using PrintLib.Application.Library;
using PrintLib.Domain.Printing;

namespace PrintLib.Application.Printing;

/// <summary>How often a file was printed, and when for the last time.</summary>
public sealed record PrintSummary(int Printed, int Failed, DateTime? LastPrintedAtUtc);

/// <param name="Succeeded">Whether the print worked.</param>
/// <param name="Date">The day of the print; today if left out.</param>
public sealed record LogPrintRequest(bool Succeeded, string? Note, DateOnly? Date);

public sealed class LogPrintValidator : AbstractValidator<LogPrintRequest>
{
    public LogPrintValidator()
    {
        RuleFor(r => r.Note).MaximumLength(500);
        RuleFor(r => r.Date).Must(d => d is null || d.Value.Year >= 2000)
            .WithMessage("Das Datum ist ungültig.").WithErrorCode("dateInvalid");
    }
}

/// <summary>The prints of a model, as the user entered them.</summary>
public sealed class PrintHistoryService(
    IPrintJobRepository jobs,
    ILibraryRepository library,
    ICurrentUser currentUser,
    TimeProvider time,
    IValidator<LogPrintRequest> validator)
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

    /// <summary>"Printed it": notes a print of the model. The stock of filament is not touched.</summary>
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
            Note = request.Note?.Trim() ?? string.Empty,
        };
        jobs.Add(job);
        await jobs.SaveAsync(cancellationToken);
        return job;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        jobs.Remove(
            await jobs.FindAsync(Owner, id, cancellationToken)
            ?? throw new AppException(ErrorKind.NotFound, "printNotFound", "Der Eintrag wurde nicht gefunden."));
        await jobs.SaveAsync(cancellationToken);
    }

    private async Task<Domain.Library.LibraryFile> EnsureFileAsync(Guid fileId, CancellationToken cancellationToken) =>
        await library.FindAsync(Owner, fileId, cancellationToken)
        ?? throw new AppException(ErrorKind.NotFound, "fileNotFound", "Datei nicht gefunden.");
}
