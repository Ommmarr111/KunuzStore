using Kunuz.Api.Common;
using Kunuz.Application.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace Kunuz.Api.Controllers;

[ApiController]
[Route("api/v1/categories")]
public sealed class CategoriesController(CatalogService catalog) : ControllerBase
{
    [HttpGet]
    public async Task<ApiResponse<IReadOnlyList<CategoryDto>>> List(CancellationToken ct)
        => ApiResponse.Ok(await catalog.ListCategoriesAsync(ct));
}
