using Kunuz.Api.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Kunuz.Api.Controllers;

[ApiController]
[Route("api/v1/health")]
public sealed class HealthController(HealthCheckService healthChecks) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<ApiResponse<HealthResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var report = await healthChecks.CheckHealthAsync(ct);

        return report.Status == HealthStatus.Healthy
            ? Ok(ApiResponse.Ok(new HealthResponse("healthy")))
            : StatusCode(StatusCodes.Status503ServiceUnavailable,
                ApiResponse.Fail("SERVICE_UNAVAILABLE", "The database is unreachable."));
    }
}

public sealed record HealthResponse(string Status);
