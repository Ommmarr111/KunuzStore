namespace Kunuz.Application.Common.Models;

/// <summary>Paging values that are always safe to query with.</summary>
public readonly record struct PageRequest
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;

    public int Page { get; }
    public int Limit { get; }
    public int Skip => (Page - 1) * Limit;

    public PageRequest(int? page, int? limit)
    {
        Limit = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
        // The upper bound keeps Skip from overflowing into a negative offset.
        Page = Math.Clamp(page ?? 1, 1, int.MaxValue / Limit);
    }
}
