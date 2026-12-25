using System.Net;

namespace Kunuz.Tests.Integration;

[Collection(ApiCollection.Name)]
public class ApiTests(ApiFixture fixture)
{
    [Fact]
    public async Task Health_reports_healthy()
    {
        var response = await fixture.Api.CreateClient().GetAsync("/api/v1/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"data":{"status":"healthy"},"success":true}""", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_reports_503_when_the_database_is_down()
    {
        await using var api = ApiFixture.CreateApi(
            "Server=127.0.0.1,1;Database=Kunuz;User Id=sa;Password=x;Encrypt=false;Connect Timeout=2");
        var response = await api.CreateClient().GetAsync("/api/v1/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("\"code\":\"SERVICE_UNAVAILABLE\"", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("GET", "/api/v1/nope", HttpStatusCode.NotFound, "NOT_FOUND")]
    [InlineData("POST", "/api/v1/health", HttpStatusCode.MethodNotAllowed, "METHOD_NOT_ALLOWED")]
    public async Task Framework_errors_use_the_envelope(string method, string path, HttpStatusCode status, string code)
    {
        var response = await fixture.Api.CreateClient().SendAsync(new HttpRequestMessage(new(method), path));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(status, response.StatusCode);
        Assert.Contains("\"success\":false", body);
        Assert.Contains($"\"code\":\"{code}\"", body);
    }
}
