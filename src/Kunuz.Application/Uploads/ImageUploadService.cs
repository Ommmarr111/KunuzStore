using Kunuz.Application.Common.Exceptions;
using Kunuz.Application.Common.Interfaces;
using Kunuz.Domain.Exceptions;

namespace Kunuz.Application.Uploads;

public sealed record UploadedImageDto(string Url);

public sealed class ImageUploadService(IStorageService storage)
{
    public const int MaxBytes = 5 * 1024 * 1024;
    private const int SignatureLength = 12;

    public async Task<UploadedImageDto> UploadAsync(
        Stream content, long length, string? fileName, string? contentType, CancellationToken ct)
    {
        if (length == 0) throw InvalidImage("The file is empty.");
        if (length > MaxBytes) throw new FileTooLargeException("Images can be at most 5 MB.");

        var header = new byte[SignatureLength];
        var read = await content.ReadAtLeastAsync(header, SignatureLength, throwOnEndOfStream: false, ct);
        content.Position = 0;

        // The bytes decide what the file is; the name and declared type must then agree with them.
        var actual = DetectMimeType(header.AsSpan(0, read))
            ?? throw InvalidImage("Only JPEG, PNG and WebP images are allowed.");
        if (!string.Equals(contentType, actual, StringComparison.OrdinalIgnoreCase)
            || MimeTypeOfExtension(fileName) != actual)
            throw InvalidImage("The file's name or type does not match its content.");

        return new UploadedImageDto(await storage.UploadImageAsync(content, ct));
    }

    public static string? DetectMimeType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return "image/jpeg";
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return "image/png";
        // RIFF is a shared container (WAV and AVI too), so the form type after the size matters.
        if (bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        return null;
    }

    private static string? MimeTypeOfExtension(string? fileName) => Path.GetExtension(fileName)?.ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => null,
    };

    private static DomainException InvalidImage(string message) => new("INVALID_IMAGE", message);
}
