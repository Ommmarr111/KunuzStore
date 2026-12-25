using Kunuz.Api.Common;
using Kunuz.Application.Admin;
using Kunuz.Application.Common.Models;
using Kunuz.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kunuz.Api.Controllers.Admin;

[ApiController]
[Authorize]
[Route("api/v1/admin")]
public sealed class AdminOrdersController(AdminOrderService orders) : ControllerBase
{
    // Order ids are nullable because MVC turns a blank one into null, and would then answer 400 instead of 404.

    /// <param name="to">A date such as 2026-12-25 includes that whole UTC day.</param>
    [HttpGet("orders")]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<ApiResponse<PagedResult<OrderDto>>> List(
        string? status, string? from, string? to, int? page, int? limit, CancellationToken ct)
        => ApiResponse.Ok(await orders.ListAsync(OrderFilter.Parse(status, from, to), new PageRequest(page, limit), ct));

    [HttpGet("orders/{id}")]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ApiResponse<OrderDto>> Get(string? id, CancellationToken ct)
        => ApiResponse.Ok(await orders.GetAsync(id, ct));

    [HttpPatch("orders/{id}/status")]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ApiResponse<OrderDto>> ChangeStatus(
        string? id, UpdateOrderStatusRequest request, CancellationToken ct)
        => ApiResponse.Ok(await orders.ChangeStatusAsync(id, request, ct));

    [HttpGet("stats")]
    public async Task<ApiResponse<StatsDto>> Stats(CancellationToken ct)
        => ApiResponse.Ok(await orders.GetStatsAsync(ct));
}
