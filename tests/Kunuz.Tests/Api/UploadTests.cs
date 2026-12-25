using System.Net;
using System.Net.Http.Headers;
using Kunuz.Application.Common.Exceptions;
using Kunuz.Application.Common.Interfaces;
using Kunuz.Application.Uploads;
using Kunuz.Infrastructure.Storage;
using Kunuz.Tests.Integration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kunuz.Tests.Api;

/// <summary>Real HTTP and real validation; only the image host is fake.</summary>
public sealed class UploadTests : IAsyncDisposable
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, .. new byte[20]];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[20]];
    private static readonly byte[] WebP = [.. "RIFF"u8, 1, 2, 3, 4, .. "WEBPVP8 "u8, .. new byte[20]];

    private readonly WebApplicationFactory<Program> _api = ApiFixture.CreateApi("Server=unused");
    private FakeStorageService Storage => (FakeStorageService)_api.Services.GetRequiredService<IStorageService>();

    [Fact]
    public async Task Accepts_jpeg_png_and_webp_and_stores_every_byte()
    {
        (byte[] Bytes, string Name, string Type)[] files =
            [(Jpeg, "a.jpg", "image/jpeg"), (Jpeg, "a.JPEG", "image/jpeg"), (Png, "صورة.png", "image/png"), (WebP, "a.webp", "image/webp")];

        foreach (var (bytes, name, type) in files)
        {
            var data = await (await PostAsync(bytes, name, type)).DataAsync();
            Assert.StartsWith("https://", data.GetProperty("url").GetString());
            Assert.Equal(bytes, Storage.Uploads.Last());
        }
    }

    [Fact]
    public async Task Rejects_anything_whose_name_type_and_content_disagree()
    {
        var html = "<html><script>alert(1)</script></html>"u8.ToArray();
        var wav = (byte[])[.. "RIFF"u8, 1, 2, 3, 4, .. "WAVEfmt "u8];
        (byte[] Bytes, string Name, string Type)[] files =
        [
            (html, "a.jpg", "image/jpeg"),          // script dressed as an image
            (Png, "a.jpg", "image/jpeg"),           // PNG named and declared as JPEG
            (Png, "a.jpg", "image/png"),            // wrong extension only
            (Png, "a.png", "image/jpeg"),           // wrong type only
            (Png, "a.png.exe", "image/png"),
            (Png, "a", "image/png"),
            (wav, "a.webp", "image/webp"),          // RIFF, but not WebP
            ("GIF89a"u8.ToArray(), "a.gif", "image/gif"),
            ("<svg/>"u8.ToArray(), "a.svg", "image/svg+xml"),
            (Jpeg[..2], "a.jpg", "image/jpeg"),
            ([], "a.jpg", "image/jpeg"),
        ];

        foreach (var (bytes, name, type) in files)
            await (await PostAsync(bytes, name, type)).AssertErrorAsync(HttpStatusCode.BadRequest, "INVALID_IMAGE");
        Assert.Empty(Storage.Uploads);
    }

    [Fact]
    public async Task Enforces_the_5_MB_cap_exactly()
    {
        await (await PostAsync(JpegOf(ImageUploadService.MaxBytes), "a.jpg", "image/jpeg")).DataAsync();
        await (await PostAsync(JpegOf(ImageUploadService.MaxBytes + 1), "a.jpg", "image/jpeg"))
            .AssertErrorAsync(HttpStatusCode.RequestEntityTooLarge, "PAYLOAD_TOO_LARGE");
        Assert.Single(Storage.Uploads);
    }

    /// <summary>The in-memory test server ignores request size limits, so this one needs the real web server.</summary>
    [Fact]
    public async Task Kestrel_stops_oversized_requests_with_413()
    {
        await using var api = ApiFixture.CreateApi("Server=unused");
        api.UseKestrel(0);
        var client = api.CreateAdminClient();
        client.DefaultRequestHeaders.ExpectContinue = true;

        await (await PostAsync(JpegOf(8 * 1024 * 1024), "a.jpg", "image/jpeg", client))
            .AssertErrorAsync(HttpStatusCode.RequestEntityTooLarge, "PAYLOAD_TOO_LARGE");
        await (await PostAsync(Jpeg, "a.jpg", "image/jpeg", client)).DataAsync();
    }

    [Fact]
    public async Task Missing_file_is_a_validation_error()
        => await (await _api.CreateAdminClient().PostAsync("/api/v1/admin/uploads",
                new MultipartFormDataContent { { new StringContent("x"), "other" } }))
            .AssertErrorAsync(HttpStatusCode.BadRequest, "VALIDATION_ERROR");

    [Fact]
    public async Task Unconfigured_cloudinary_is_a_503_that_names_the_key_only_in_the_log()
    {
        var real = new CloudinaryStorageService(new ConfigurationBuilder().Build());
        var error = await Assert.ThrowsAsync<StorageUnavailableException>(
            () => real.UploadImageAsync(new MemoryStream(Jpeg), CancellationToken.None));
        Assert.Contains("CLOUDINARY_CLOUD_NAME", error.Message);

        await using var api = _api.WithWebHostBuilder(host => host.ConfigureTestServices(s => s.AddSingleton<IStorageService>(real)));
        var response = await PostAsync(Jpeg, "a.jpg", "image/jpeg", api.CreateAdminClient());
        Assert.DoesNotContain("CLOUDINARY", await response.Content.ReadAsStringAsync());
        await response.AssertErrorAsync(HttpStatusCode.ServiceUnavailable, "STORAGE_UNAVAILABLE");
    }

    private static byte[] JpegOf(int size)
    {
        var bytes = new byte[size];
        Jpeg.CopyTo(bytes, 0);
        return bytes;
    }

    private Task<HttpResponseMessage> PostAsync(byte[] bytes, string name, string type, HttpClient? client = null)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(type);
        return (client ?? _api.CreateAdminClient()).PostAsync("/api/v1/admin/uploads",
            new MultipartFormDataContent { { file, "file", name } });
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();
}
