using Kunuz.Api.Common;
using Kunuz.Application.Uploads;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kunuz.Api.Controllers.Admin;

[ApiController]
[Authorize]
[Route("api/v1/admin/uploads")]
public sealed class AdminUploadsController(ImageUploadService uploads) : ControllerBase
{
    // Room for the multipart wrapping around a file that is itself at the limit.
    private const int MaxRequestBytes = ImageUploadService.MaxBytes + 64 * 1024;

    [HttpPost]
    [RequestSizeLimit(MaxRequestBytes)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ApiResponse<UploadedImageDto>> Upload(IFormFile file, CancellationToken ct)
    {
        await using var content = file.OpenReadStream();
        return ApiResponse.Ok(await uploads.UploadAsync(content, file.Length, file.FileName, file.ContentType, ct));
    }
}
