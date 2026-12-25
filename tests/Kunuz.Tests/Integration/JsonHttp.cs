using System.Net;
using System.Text.Json;

namespace Kunuz.Tests.Integration;

internal static class JsonHttp
{
    public static async Task<JsonElement> DataAsync(this HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var json = await response.JsonAsync(expected);
        Assert.True(json.GetProperty("success").GetBoolean());
        return json.GetProperty("data");
    }

    public static async Task AssertErrorAsync(this HttpResponseMessage response, HttpStatusCode expected, string code)
    {
        var json = await response.JsonAsync(expected);
        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal(code, json.GetProperty("error").GetProperty("code").GetString());
    }

    private static async Task<JsonElement> JsonAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"Expected {expected}, got {response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement;
    }
}
