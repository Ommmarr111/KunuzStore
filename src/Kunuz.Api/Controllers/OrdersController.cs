using Kunuz.Api.Common;
using Kunuz.Application.Orders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Kunuz.Api.Controllers;

[ApiController]
[Route("api/v1/orders")]
public sealed class OrdersController(OrderService orders) : ControllerBase
{
    /// <summary>201 for a new order; 200 when an Idempotency-Key replays an earlier one.</summary>
    [HttpPost]
    [EnableRateLimiting(RateLimiting.OrdersPolicy)]
    [ProducesResponseType<ApiResponse<OrderDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiResponse<OrderDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Create(CreateOrderRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var result = await orders.CreateAsync(request, idempotencyKey, ct);
        return StatusCode(result.Replayed ? StatusCodes.Status200OK : StatusCodes.Status201Created,
            ApiResponse.Ok(result.Order));
    }
}
