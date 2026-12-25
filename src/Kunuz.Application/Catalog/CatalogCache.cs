using Microsoft.Extensions.Caching.Memory;

namespace Kunuz.Application.Catalog;

/// <summary>
/// In-process cache for public catalogue reads. KunuzDbContext invalidates it on every category or product change.
/// </summary>
public sealed class CatalogCache : IDisposable
{
    public static readonly TimeSpan TimeToLive = TimeSpan.FromMinutes(5);   // safety net, e.g. for manual SQL edits
    private const int MaxEntries = 500;   // query strings are chosen by clients, so memory must be bounded

    private readonly MemoryCache _entries = new(new MemoryCacheOptions { SizeLimit = MaxEntries });
    private long _version;

    public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> load)
    {
        // The version is read before loading. If the catalogue changes meanwhile, the result is stored
        // under a version nobody asks for any more, so a slow read can never bring stale data back.
        var versionedKey = (Interlocked.Read(ref _version), key);
        if (_entries.TryGetValue(versionedKey, out T? cached)) return cached!;

        var value = await load();
        _entries.Set(versionedKey, value, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeToLive,
            Size = 1,
        });
        return value;
    }

    public void Invalidate()
    {
        Interlocked.Increment(ref _version);
        _entries.Clear();
    }

    public void Dispose() => _entries.Dispose();
}
