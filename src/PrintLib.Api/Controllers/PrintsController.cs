using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintLib.Application.Printing;

namespace PrintLib.Api.Controllers;

public sealed record AssignPrintRequest(Guid? FileId);

public sealed record PrinterDto(bool Configured, bool Connected);

public sealed record SuggestRequest(IReadOnlyList<UsageLineRequest> Lines);

/// <summary>Prints across all models: unassigned ones, changes and the evaluation of the consumption.</summary>
[ApiController]
[Authorize]
[Route("api/prints")]
public sealed class PrintsController(PrintHistoryService history, IPrinterConnection printer) : ControllerBase
{
    /// <summary>Whether a printer is configured and connected.</summary>
    [HttpGet("printer")]
    public PrinterDto Printer() => new(printer.IsConfigured, printer.IsConnected);

    /// <summary>Prints the printer reported that belong to no model yet.</summary>
    [HttpGet("unassigned")]
    public async Task<IEnumerable<PrintEntryDto>> Unassigned(CancellationToken cancellationToken) =>
        (await history.ListUnassignedAsync(cancellationToken)).Select(PrintEntryDto.From);

    [HttpPut("{id:guid}")]
    public async Task<PrintEntryDto> Update(Guid id, UpdatePrintRequest request, CancellationToken cancellationToken) =>
        PrintEntryDto.From(await history.UpdateAsync(id, request, cancellationToken));

    [HttpPut("{id:guid}/file")]
    public async Task<IActionResult> Assign(Guid id, AssignPrintRequest request, CancellationToken cancellationToken)
    {
        await history.AssignAsync(id, request.FileId, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await history.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Consumption and cost per model, per spool and per month. Dates as yyyy-MM-dd; "to" is included.</summary>
    [HttpGet("usage")]
    public Task<UsageReport> Usage([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        history.ReportAsync(
            from?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            to?.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            cancellationToken);

    [HttpPost("suggest-spools")]
    public async Task<IReadOnlyList<UsageLineRequest>> Suggest(SuggestRequest request, CancellationToken cancellationToken) =>
        await history.SuggestSpoolsAsync(request.Lines, cancellationToken);
}
