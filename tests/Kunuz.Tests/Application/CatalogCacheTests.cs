using Kunuz.Application.Catalog;

namespace Kunuz.Tests.Application;

public class CatalogCacheTests
{
    private readonly CatalogCache _cache = new();
    private int _loads;

    private Task<int> ReadAsync(string key = "k") => _cache.GetOrCreateAsync(key, () => Task.FromResult(++_loads));

    [Fact]
    public async Task Loads_once_per_key_until_invalidated()
    {
        Assert.Equal(1, await ReadAsync());
        Assert.Equal(1, await ReadAsync());
        Assert.Equal(2, await ReadAsync("other"));

        _cache.Invalidate();
        Assert.Equal(3, await ReadAsync());
        Assert.Equal(3, await ReadAsync());
    }

    [Fact]
    public async Task A_read_that_started_before_a_change_cannot_bring_stale_data_back()
    {
        var database = new TaskCompletionSource<int>();
        var slowRead = _cache.GetOrCreateAsync("k", () => database.Task);

        _cache.Invalidate();        // the catalogue changes while the old query is still running
        database.SetResult(-1);     // the old query then returns stale data
        await slowRead;

        Assert.Equal(1, await ReadAsync());
    }

    [Fact]
    public async Task Failed_loads_are_not_cached()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _cache.GetOrCreateAsync<int>("k", () => throw new InvalidOperationException()));
        Assert.Equal(1, await ReadAsync());
    }
}
