using Kunuz.Application.Admin;
using Kunuz.Domain.Enums;
using Kunuz.Domain.Exceptions;

namespace Kunuz.Tests.Application;

public class OrderFilterTests
{
    [Fact]
    public void Date_only_range_covers_both_whole_utc_days()
    {
        var filter = OrderFilter.Parse(null, "2026-12-24", "2026-12-25");
        Assert.Equal(new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc), filter.From);
        Assert.Equal(new DateTime(2026, 12, 26, 0, 0, 0, DateTimeKind.Utc), filter.Before);
    }

    [Fact]
    public void Same_day_and_same_instant_are_valid_ranges()
    {
        Assert.NotNull(OrderFilter.Parse(null, "2026-12-25", "2026-12-25"));
        Assert.NotNull(OrderFilter.Parse(null, "2026-12-25T10:00:00Z", "2026-12-25T10:00:00Z"));
    }

    [Fact]
    public void Offsets_are_converted_to_utc_and_a_missing_offset_means_utc()
    {
        Assert.Equal(new DateTime(2026, 12, 24, 22, 0, 0), OrderFilter.Parse(null, "2026-12-25T00:00:00+02:00", null).From);
        Assert.Equal(new DateTime(2026, 12, 25, 0, 0, 0), OrderFilter.Parse(null, "2026-12-25T00:00", null).From);
        Assert.Equal(new DateTime(2026, 12, 25, 1, 2, 3, 456), OrderFilter.Parse(null, "2026-12-25T01:02:03.456Z", null).From);
    }

    [Fact]
    public void Blank_filters_are_ignored_and_the_last_date_does_not_overflow()
    {
        Assert.Equal(new OrderFilter(null, null, null), OrderFilter.Parse("", " ", null));
        Assert.Equal(DateTime.MaxValue, OrderFilter.Parse(null, null, "9999-12-31").Before);
    }

    [Theory]
    [InlineData("new", OrderStatus.New)]
    [InlineData("CANCELLED", OrderStatus.Cancelled)]
    public void Status_keys_are_parsed(string key, OrderStatus expected)
        => Assert.Equal(expected, OrderFilter.Parse(key, null, null).Status);

    [Theory]
    [InlineData("done", null, null)]
    [InlineData("0", null, null)]
    [InlineData("new,shipped", null, null)]
    [InlineData("جديد", null, null)]
    [InlineData(null, "25/12/2026", null)]
    [InlineData(null, null, "2026-13-01")]
    [InlineData(null, "yesterday", null)]
    [InlineData(null, "2026-12-26", "2026-12-25")]
    [InlineData(null, "2026-12-25T10:00:01Z", "2026-12-25T10:00:00Z")]
    public void Invalid_filters_are_rejected(string? status, string? from, string? to)
        => Assert.Equal("VALIDATION_ERROR",
            Assert.Throws<DomainException>(() => OrderFilter.Parse(status, from, to)).Code);
}
