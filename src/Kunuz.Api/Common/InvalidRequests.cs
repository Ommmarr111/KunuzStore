using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace Kunuz.Api.Common;

public static class InvalidRequests
{
    public static IActionResult ToResponse(ActionContext context)
    {
        // MVC reports an oversized form as a binding error; answer 413 so the client knows the real reason.
        var limit = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>()?.MaxRequestBodySize;
        return context.HttpContext.Request.ContentLength > limit
            ? new ObjectResult(ApiResponse.FromStatusCode(StatusCodes.Status413PayloadTooLarge))
                { StatusCode = StatusCodes.Status413PayloadTooLarge }
            : new BadRequestObjectResult(ApiResponse.Fail("VALIDATION_ERROR",
                "The request is malformed or has missing or invalid fields."));
    }
}
