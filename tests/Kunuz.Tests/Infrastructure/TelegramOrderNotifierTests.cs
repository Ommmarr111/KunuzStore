using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Kunuz.Application.Orders;
using Kunuz.Domain.Enums;
using Kunuz.Infrastructure.Notifications;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Kunuz.Tests.Infrastructure;

public class TelegramOrderNotifierTests
{
    private const string Token = "123:secret-token";
    private readonly RecordingLogger _logger = new();

    [Fact]
    public async Task Sends_literal_text_whatever_the_customer_typed()
    {
        var telegram = new FakeTelegram();
        await RunAsync(telegram, notifier => notifier.OrderCreated(Order(name: "<b>أحمد</b> & _*[x](y)`", notes: "</a> http://x.co")));

        var (url, body) = Assert.Single(telegram.Requests);
        Assert.Equal($"https://api.telegram.org/bot{Token}/sendMessage", url);
        Assert.Equal("-100200", body.GetProperty("chat_id").GetString());
        Assert.False(body.TryGetProperty("parse_mode", out _));
        var text = body.GetProperty("text").GetString()!;
        Assert.Contains("<b>أحمد</b> & _*[x](y)`", text);
        Assert.Contains("</a> http://x.co", text);
        Assert.Contains("KZ-1001", text);
        Assert.Contains("4,201 ج.م", text);
        Assert.Contains("سجادة (كبير) × 2", text);
        Assert.Empty(_logger.Messages);
    }

    [Fact]
    public async Task A_failure_is_logged_without_the_token_and_the_next_order_still_goes_out()
    {
        var telegram = new FakeTelegram(
            _ => throw new HttpRequestException("network down"),
            _ => new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("chat not found") },
            _ => new HttpResponseMessage(HttpStatusCode.OK));

        await RunAsync(telegram, notifier =>
        {
            for (var i = 1; i <= 3; i++) notifier.OrderCreated(Order(id: $"KZ-{i}"));
        });

        Assert.Equal(3, telegram.Requests.Count);
        Assert.Equal(2, _logger.Messages.Count);
        Assert.Contains(_logger.Messages, m => m.Contains("KZ-1") && m.Contains("network down"));
        Assert.Contains(_logger.Messages, m => m.Contains("KZ-2") && m.Contains("chat not found"));
        Assert.DoesNotContain(_logger.Messages, m => m.Contains("secret-token"));
    }

    [Fact]
    public async Task A_hanging_telegram_never_blocks_callers_even_when_the_queue_fills_up()
    {
        using var notifier = Create(new HangingTelegram());
        await notifier.StartAsync(CancellationToken.None);

        var watch = Stopwatch.StartNew();
        for (var i = 0; i < TelegramOrderNotifier.QueueCapacity + 10; i++) notifier.OrderCreated(Order());
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"took {watch.Elapsed}");
        Assert.Contains(_logger.Messages, m => m.Contains("dropped"));

        // Shutdown gives up when the host's patience runs out.
        using var patience = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await notifier.StopAsync(patience.Token);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(4), $"took {watch.Elapsed}");
    }

    [Fact]
    public async Task A_hanging_request_times_out_after_about_five_seconds()
    {
        var watch = Stopwatch.StartNew();
        await RunAsync(new HangingTelegram(), notifier => notifier.OrderCreated(Order()));

        Assert.InRange(watch.Elapsed.TotalSeconds, 4, 9);
        Assert.Contains("KZ-1001", Assert.Single(_logger.Messages));
    }

    [Theory]
    [InlineData("", "-100200")]
    [InlineData(Token, "")]
    public async Task Missing_configuration_warns_once_and_does_nothing(string token, string chatId)
    {
        var telegram = new FakeTelegram();
        await RunAsync(telegram, notifier => notifier.OrderCreated(Order()), token, chatId);

        Assert.Empty(telegram.Requests);
        Assert.Contains("TELEGRAM_BOT_TOKEN", Assert.Single(_logger.Messages));
    }

    [Fact]
    public void Long_orders_are_cut_to_fit_but_keep_the_essentials()
    {
        var items = Enumerable.Repeat(new OrderItemDto(Guid.NewGuid(), new string('س', 150), 10m, 1, null, null), 50);
        var text = OrderMessage.Format(Order() with { Items = [.. items] });

        Assert.InRange(text.Length, 3900, 4096);
        Assert.Contains("01012345678", text);
        Assert.EndsWith("…", text);
    }

    /// <summary>Starts, acts, then stops; stopping waits for the queue to drain.</summary>
    private async Task RunAsync(HttpMessageHandler telegram, Action<TelegramOrderNotifier> act,
        string token = Token, string chatId = "-100200")
    {
        using var notifier = Create(telegram, token, chatId);
        await notifier.StartAsync(CancellationToken.None);
        act(notifier);
        await notifier.StopAsync(CancellationToken.None);
    }

    private TelegramOrderNotifier Create(HttpMessageHandler telegram, string token = Token, string chatId = "-100200")
        => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TELEGRAM_BOT_TOKEN"] = token,
            ["TELEGRAM_CHAT_ID"] = chatId,
        }).Build(), _logger, telegram);

    private static OrderDto Order(string id = "KZ-1001", string name = "أحمد", string? notes = null) => new(
        id, new CustomerDto(name, "01012345678", "القاهرة", "شارع التحرير", notes),
        [new OrderItemDto(Guid.NewGuid(), "سجادة", 2100.50m, 2, "المقاس", "كبير")],
        4201.00m, OrderStatus.New, DateTime.UtcNow);

    private sealed class FakeTelegram(params Func<HttpRequestMessage, HttpResponseMessage>[] replies) : HttpMessageHandler
    {
        public List<(string Url, JsonElement Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add((request.RequestUri!.ToString(),
                JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)).RootElement));
            return Requests.Count <= replies.Length
                ? replies[Requests.Count - 1](request)
                : new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    private sealed class HangingTelegram : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new UnreachableException();
        }
    }

    private sealed class RecordingLogger : ILogger<TelegramOrderNotifier>
    {
        public ConcurrentQueue<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? e, Func<TState, Exception?, string> format)
            => Messages.Enqueue($"{format(state, e)} {e}");
    }
}
