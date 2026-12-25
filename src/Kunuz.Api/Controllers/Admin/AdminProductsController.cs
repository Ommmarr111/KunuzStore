using Kunuz.Api.Common;
using Kunuz.Application.Admin;
using Kunuz.Application.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kunuz.Api.Controllers.Admin;

[ApiController]
[Authorize]
[Route("api/v1/admin/products")]
public sealed class AdminProductsController(AdminProductService products) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<ApiResponse<ProductDto>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateProductRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(await products.CreateAsync(request, ct)));

    [HttpPatch("{id:guid}")]
    public async Task<ApiResponse<ProductDto>> Update(Guid id, UpdateProductRequest request, CancellationToken ct)
        => ApiResponse.Ok(await products.UpdateAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<ApiResponse<DeletedDto>> Delete(Guid id, CancellationToken ct)
    {
        await products.DeleteAsync(id, ct);
        return ApiResponse.Ok(new DeletedDto(id));
    }
}
