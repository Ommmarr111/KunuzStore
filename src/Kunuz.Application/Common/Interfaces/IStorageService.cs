namespace Kunuz.Application.Common.Interfaces;

public interface IStorageService
{
    /// <summary>Stores an already validated image and returns its public https URL.</summary>
    Task<string> UploadImageAsync(Stream content, CancellationToken ct);
}
