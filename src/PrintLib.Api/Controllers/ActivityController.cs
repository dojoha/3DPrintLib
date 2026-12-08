using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintLib.Application.Processing;

namespace PrintLib.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/activity")]
public sealed class ActivityController(ActivityService activity) : ControllerBase
{
    [HttpGet]
    public Task<Activity> Get(CancellationToken cancellationToken) => activity.GetAsync(cancellationToken);
}
