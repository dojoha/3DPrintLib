using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintLib.Application.Printing;
using PrintLib.Domain.Users;

namespace PrintLib.Api.Controllers;

/// <summary>The printer that is watched. Only administrators; the access code is never sent back.</summary>
[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/printer/settings")]
public sealed class PrinterSettingsController(PrinterSettingsService settings) : ControllerBase
{
    [HttpGet]
    public Task<PrinterSettingsView> Get(CancellationToken cancellationToken) => settings.GetAsync(cancellationToken);

    [HttpPut]
    public async Task<IActionResult> Save(PrinterSettingsRequest request, CancellationToken cancellationToken)
    {
        await settings.SaveAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Tries the values of the form without saving them.</summary>
    [HttpPost("test")]
    public Task<PrinterTestResult> Test(PrinterSettingsRequest request, CancellationToken cancellationToken) =>
        settings.TestAsync(request, cancellationToken);
}
