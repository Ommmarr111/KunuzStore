using Kunuz.Api.Common;
using Kunuz.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Kunuz.Api.Controllers.Admin;

public sealed record LoginRequest(string? Username, string? Password);

[ApiController]
[AllowAnonymous]
[Route("api/v1/admin/login")]
public sealed class AdminAuthController(AdminAuthService auth) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(RateLimiting.LoginPolicy)]
    [ProducesResponseType<ApiResponse<AccessToken>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrEmpty(request.Password))
            return BadRequest(ApiResponse.Fail("VALIDATION_ERROR", "username and password are required."));

        return await auth.LoginAsync(request.Username, request.Password, ct) is { } token
            ? Ok(ApiResponse.Ok(token))
            : Unauthorized(ApiResponse.Fail("INVALID_CREDENTIALS", "The username or password is incorrect."));
    }
}
