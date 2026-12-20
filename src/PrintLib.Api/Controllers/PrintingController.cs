using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PrintLib.Application.Common;
using PrintLib.Application.Library;
using PrintLib.Application.Printing;
using PrintLib.Domain.Printing;

namespace PrintLib.Api.Controllers;

public sealed record PrintJobSlotDto(
    int Slot, string Material, string ColorHex, Guid? SpoolId, decimal? PlannedGrams, decimal BookedGrams);

public sealed record PrintJobDto(
    Guid Id, Guid? FileId, string ProjectName, PrintJobStatus Status, DateTime CreatedAtUtc, int? PrintTimeSeconds,
    int ProgressPercent, string Warning, IReadOnlyList<PrintJobSlotDto> Slots, string? DownloadPath, bool Manual = false, string Note = "", DateTime? FinishedAtUtc = null,
    DateTime? StartedAtUtc = null, int? ErrorCode = null)
{
    public static PrintJobDto From(PrintJob job, string? downloadPath = null) => new(
        job.Id, job.FileId, job.ProjectName, job.Status, job.CreatedAtUtc, job.PrintTimeSeconds, job.ProgressPercent,
        job.Warning,
        [.. job.Slots.OrderBy(s => s.Slot).Select(s => new PrintJobSlotDto(
            s.Slot, s.Material, s.ColorHex, s.SpoolId, s.PlannedGrams, s.BookedGrams))],
        downloadPath, job.Manual, job.Note, job.FinishedAtUtc, job.StartedAtUtc, job.ErrorCode);
}

public sealed record PrinterStatusDto(bool Configured, bool Connected, PrinterStatus? Status);

public sealed record PrintJobList(bool PrinterConfigured, bool PrinterConnected, IReadOnlyList<PrintJobDto> Jobs);

public sealed record AssignSpoolRequest(Guid? SpoolId);

public sealed record BookRequest(int Percent);

public sealed record SlicerTokenDto(string Token);

[ApiController]
[Authorize]
[Route("api")]
public sealed class PrintingController(
    PrintJobService printing,
    ICurrentUser currentUser,
    IPrinterConnection printer,
    PrinterStatusStore printerStatus,
    IFileStorage storage,
    IDataProtectionProvider protection) : ControllerBase
{
    public const string TokenHeader = "X-PrintLib-Token";

    // The slicer cannot sign in, so the address of the download carries a signed ticket that expires.
    private static readonly TimeSpan DownloadLifetime = TimeSpan.FromMinutes(15);

    private ITimeLimitedDataProtector Protector => protection.CreateProtector("slicer-download").ToTimeLimitedDataProtector();

    [HttpPost("files/{fileId:guid}/print-jobs")]
    public async Task<PrintJobDto> Open(Guid fileId, CancellationToken cancellationToken)
    {
        var job = await printing.OpenAsync(currentUser.Id, fileId, cancellationToken);
        return PrintJobDto.From(job, DownloadPath(job));
    }

    [HttpGet("print-jobs")]
    public async Task<PrintJobList> List(CancellationToken cancellationToken) => new(
        printer.IsConfigured,
        printer.IsConnected,
        [.. (await printing.ListAsync(currentUser.Id, cancellationToken)).Select(j => PrintJobDto.From(j, DownloadPath(j)))]);

    [HttpGet("printer/status")]
    public PrinterStatusDto Status() => new(printer.IsConfigured, printer.IsConnected, printerStatus.Status);

    [HttpPut("print-jobs/{id:guid}/slots/{slot:int}")]
    public async Task<IActionResult> Assign(Guid id, int slot, AssignSpoolRequest request, CancellationToken cancellationToken)
    {
        await printing.AssignAsync(currentUser.Id, id, slot, request.SpoolId, cancellationToken);
        return NoContent();
    }

    [HttpPost("print-jobs/{id:guid}/book")]
    public async Task<IActionResult> Book(Guid id, BookRequest request, CancellationToken cancellationToken)
    {
        await printing.BookAsync(currentUser.Id, id, request.Percent, cancellationToken);
        return NoContent();
    }

    [HttpPost("print-jobs/{id:guid}/revert")]
    public async Task<IActionResult> Revert(Guid id, CancellationToken cancellationToken)
    {
        await printing.RevertAsync(currentUser.Id, id, cancellationToken);
        return NoContent();
    }

    [HttpDelete("print-jobs/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await printing.DeleteAsync(currentUser.Id, id, cancellationToken);
        return NoContent();
    }

    [HttpPost("slicer/token")]
    public async Task<SlicerTokenDto> CreateToken(CancellationToken cancellationToken) =>
        new(await printing.CreateTokenAsync(currentUser.Id, cancellationToken));

    [HttpPost("slicer/report")]
    [AllowAnonymous]
    public async Task<ActionResult<PrintJobDto>> Report(SliceReport report, CancellationToken cancellationToken)
    {
        var owner = await printing.FindOwnerAsync(Request.Headers[TokenHeader], cancellationToken);
        return owner is null
            ? Unauthorized()
            : PrintJobDto.From(await printing.ReportSliceAsync(owner.Value, report, cancellationToken));
    }

    [HttpGet("slicer/download/{ticket}/{fileName}")]
    [AllowAnonymous]
    public async Task<IActionResult> Download(string ticket, string fileName, CancellationToken cancellationToken)
    {
        Guid owner, fileId;
        try
        {
            var parts = Protector.Unprotect(ticket).Split(':');
            (owner, fileId) = (Guid.Parse(parts[0]), Guid.Parse(parts[1]));
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return NotFound();
        }

        var file = await printing.GetProjectAsync(owner, fileId, cancellationToken);
        var content = storage.OpenRead(file.RootKey, file.RelativePath);
        return content is null ? NotFound() : File(content, "model/3mf", fileName);
    }

    private string? DownloadPath(PrintJob job)
    {
        if (job.FileId is not { } fileId)
        {
            return null;
        }

        var ticket = Protector.Protect($"{job.OwnerId}:{fileId}", DownloadLifetime);
        return $"/api/slicer/download/{ticket}/{Uri.EscapeDataString(JobCode.FileName(job.Code, job.ProjectName))}";
    }
}
