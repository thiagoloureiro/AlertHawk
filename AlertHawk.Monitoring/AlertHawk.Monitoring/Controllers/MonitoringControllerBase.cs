using AlertHawk.Authentication.Domain.Custom;
using AlertHawk.Monitoring.Infrastructure.Utils;
using Microsoft.AspNetCore.Mvc;

namespace AlertHawk.Monitoring.Controllers;

public abstract class MonitoringControllerBase : ControllerBase
{
    protected string? JwtToken => TokenUtils.GetJwtToken(HttpContext?.Request.Headers.Authorization.ToString());

    protected ObjectResult AccessDenied(string message = "This user is not authorized to do this operation") =>
        StatusCode(StatusCodes.Status403Forbidden, new Message(message));
}
