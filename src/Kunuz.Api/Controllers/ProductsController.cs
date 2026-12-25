using Kunuz.Api.Common;
using Kunuz.Application.Catalog;
using Kunuz.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace Kunuz.Api.Controllers;

[ApiController]
[Route("api/v1/products")]
public sealed class ProductsController(CatalogService catalog) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<ApiResponse<PagedResult<ProductDto>>> List(
        Guid? categoryId, string? search, bool? featured, int? page, int? limit, CancellationToken ct)
        => ApiResponse.Ok(await catalog.ListProductsAsync(
            new ProductFilter(categoryId, search, featured), new PageRequest(page, limit), ct));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ApiResponse<ProductDto>> Get(Guid id, CancellationToken ct)
        => ApiResponse.Ok(await catalog.GetProductAsync(id, ct));
}
