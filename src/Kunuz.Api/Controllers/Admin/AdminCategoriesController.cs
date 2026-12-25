using Kunuz.Api.Common;
using Kunuz.Application.Admin;
using Kunuz.Application.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kunuz.Api.Controllers.Admin;

[ApiController]
[Authorize]
[Route("api/v1/admin/categories")]
public sealed class AdminCategoriesController(AdminCategoryService categories) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<ApiResponse<CategoryDto>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateCategoryRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(await categories.CreateAsync(request, ct)));

    [HttpPatch("{id:guid}")]
    public async Task<ApiResponse<CategoryDto>> Update(Guid id, UpdateCategoryRequest request, CancellationToken ct)
        => ApiResponse.Ok(await categories.UpdateAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ApiResponse<DeletedDto>> Delete(Guid id, CancellationToken ct)
    {
        await categories.DeleteAsync(id, ct);
        return ApiResponse.Ok(new DeletedDto(id));
    }
}
