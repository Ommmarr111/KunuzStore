using System.Text;
using Kunuz.Api.Common;
using Kunuz.Application.Common.Exceptions;
using Kunuz.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kunuz.Tests;

public class GlobalExceptionHandlerTests
{
    public static TheoryData<Exception, int, string> Cases => new()
    {
        { new NotFoundException("missing"), 404, "NOT_FOUND" },
        { new ConflictException("CATEGORY_IN_USE", "in use"), 409, "CATEGORY_IN_USE" },
        { new InvalidStatusTransitionException("no"), 409, "INVALID_STATUS_TRANSITION" },
        { new DomainException("OUT_OF_STOCK", "none left"), 400, "OUT_OF_STOCK" },
        { new InvalidOperationException("secret detail"), 500, "INTERNAL_ERROR" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Maps_exceptions_without_leaking_internals(Exception exception, int status, string code)
    {
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        await new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance)
            .TryHandleAsync(context, exception, CancellationToken.None);

        var body = Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray());
        Assert.Equal(status, context.Response.StatusCode);
        Assert.Contains($"\"code\":\"{code}\"", body);
        Assert.DoesNotContain("secret detail", body);
    }
}
