using System.Net.Http.Json;
using System.Threading.Channels;
using Kunuz.Application.Common.Interfaces;
using Kunuz.Application.Orders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Kunuz.Infrastructure.Notifications;

/// <summary>
/// Requests only drop an order into a bounded queue; this background worker talks to Telegram.
/// A slow or failing Telegram therefore costs a logged warning, never an order.
/// </summary>
public sealed class TelegramOrderNotifier : BackgroundService, IOrderNotifier
{
    public const int QueueCapacity = 100;

    private readonly Channel<OrderDto> _queue = Channel.CreateBounded<OrderDto>(QueueCapacity);
    private readonly ILogger<TelegramOrderNotifier> _logger;
    private readonly HttpClient _http;
    private readonly string? _token;
    private readonly string? _chatId;

    // Not IHttpClientFactory: it logs request URLs, and Telegram puts the bot token in the URL.
    public TelegramOrderNotifier(IConfiguration configuration, ILogger<TelegramOrderNotifier> logger,
        HttpMessageHandler? handler = null)
    {
        _logger = logger;
        _token = configuration["TELEGRAM_BOT_TOKEN"]?.Trim();
        _chatId = configuration["TELEGRAM_CHAT_ID"]?.Trim();
        _http = new HttpClient(handler ?? new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(5),
        };
    }

    private bool IsConfigured => !string.IsNullOrEmpty(_token) && !string.IsNullOrEmpty(_chatId);

    public void OrderCreated(OrderDto order)
    {
        if (IsConfigured && !_queue.Writer.TryWrite(order))
            _logger.LogWarning("Notification for order {OrderId} dropped: the queue is full or closed", order.Id);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!IsConfigured)
        {
            _logger.LogWarning(
                "TELEGRAM_BOT_TOKEN or TELEGRAM_CHAT_ID is not set; new orders will not be announced on Telegram");
            return;
        }

        await foreach (var order in _queue.Reader.ReadAllAsync(stoppingToken))
            await SendAsync(order, stoppingToken);
    }

    /// <summary>On shutdown, sends what is already queued for as long as the host allows.</summary>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _queue.Writer.TryComplete();
        if (ExecuteTask is { } worker)
            await Task.WhenAny(worker, Task.Delay(Timeout.Infinite, cancellationToken));
        await base.StopAsync(cancellationToken);
    }

    private async Task SendAsync(OrderDto order, CancellationToken ct)
    {
        try
        {
            // No parse_mode: the text is sent literally, so nothing a customer types can break or format it.
            using var response = await _http.PostAsJsonAsync($"https://api.telegram.org/bot{_token}/sendMessage", new
            {
                chat_id = _chatId,
                text = OrderMessage.Format(order),
                link_preview_options = new { is_disabled = true },
            }, ct);

            if (!response.IsSuccessStatusCode)
                _logger.LogWarning("Telegram refused the notification for order {OrderId}: {StatusCode} {Response}",
                    order.Id, (int)response.StatusCode, await response.Content.ReadAsStringAsync(ct));
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(e, "Could not send the notification for order {OrderId}", order.Id);
        }
    }

    public override void Dispose()
    {
        _http.Dispose();
        base.Dispose();
    }
}
