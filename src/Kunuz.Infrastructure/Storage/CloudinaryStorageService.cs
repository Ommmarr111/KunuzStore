using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Kunuz.Application.Common.Exceptions;
using Kunuz.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Kunuz.Infrastructure.Storage;

public sealed class CloudinaryStorageService(IConfiguration configuration) : IStorageService
{
    private const string Folder = "kunuz/products";
    private readonly Lazy<Cloudinary> _client = new(() => CreateClient(configuration));

    public async Task<string> UploadImageAsync(Stream content, CancellationToken ct)
    {
        var parameters = new ImageUploadParams
        {
            // The client's file name is never used; Cloudinary assigns a random public id.
            File = new FileDescription("image", content),
            Folder = Folder,
            UseFilename = false,
            UniqueFilename = true,
        };

        try
        {
            var result = await _client.Value.UploadAsync(parameters, ct);
            if (result.Error is not null)
                throw new StorageUnavailableException($"Cloudinary rejected the upload: {result.Error.Message}");
            return result.SecureUrl?.ToString()
                ?? throw new StorageUnavailableException("Cloudinary returned no URL.");
        }
        catch (Exception e) when (e is HttpRequestException or TimeoutException
            || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new StorageUnavailableException("Cloudinary could not be reached.", e);
        }
    }

    private static Cloudinary CreateClient(IConfiguration configuration)
    {
        string Required(string key) => configuration[key] is { } value && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new StorageUnavailableException($"{key} is not configured.");

        var client = new Cloudinary(new Account(
            Required("CLOUDINARY_CLOUD_NAME"), Required("CLOUDINARY_API_KEY"), Required("CLOUDINARY_API_SECRET")));
        client.Api.Secure = true;
        client.Api.Timeout = (int)TimeSpan.FromSeconds(30).TotalMilliseconds;
        return client;
    }
}
