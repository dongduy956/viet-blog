using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Contracts.Events;
using Notification.Application.Services;
using Notification.Infrastructure.Messaging;
using Notification.Domain.Interfaces;
using Notification.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Tests;

[Collection("notification_api")]
public class telegram_webhook_test(host_notification host)
{
    private const string WebhookSecret = "telegram_webhook_test_secret";

    [Fact]
    public async Task polling_mode_does_not_expose_the_webhook_endpoint()
    {
        using var response = await host.Client.PostAsJsonAsync(
            "/webhooks/telegram",
            new { update_id = 1 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task telegram_broadcast_reply_matches_provider_message_and_is_counted_once()
    {
        await using var webhookHost = host.Host.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Telegram:PollingEnabled", "false");
            builder.UseSetting("Telegram:WebhookSecretToken", WebhookSecret);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ITelegramBotClient>();
                services.AddSingleton<ITelegramBotClient, RecordingTelegramBotClient>();
                services.AddTransient<TelegramEventHandler>();
            });
        });
        using var client = webhookHost.CreateClient();
        client.DefaultRequestHeaders.Add("X-Telegram-Bot-Api-Secret-Token", WebhookSecret);
        await using var scope = webhookHost.Services.CreateAsyncScope();
        const long campaign = 1001;
        var sent = new TelegramEvent("test", 7007, "Visit https://blog.test", DateTime.UtcNow, campaign, 2);
        await scope.ServiceProvider.GetRequiredService<TelegramEventHandler>()
            .Handle(null!, JsonSerializer.SerializeToUtf8Bytes(sent));
        foreach (var text in new[] { "Thanks", "Thanks", "/help" })
        {
            using var response = await client.PostAsJsonAsync("/webhooks/telegram", new
            {
                update_id = 4321,
                message = new
                {
                    message_id = text == "/help" ? 125 : 124,
                    @from = new { id = 7007, is_bot = false },
                    chat = new { id = 7007, type = "private" },
                    reply_to_message = new { message_id = 123 },
                    text
                }
            });
            response.EnsureSuccessStatusCode();
        }
        var report = await scope.ServiceProvider.GetRequiredService<BroadcastTrackingService>().GetAsync(campaign, default);
        var row = Assert.Single(report.Recipients);
        Assert.Equal(2, row.Position);
        Assert.Equal(1, row.Replies);
        Assert.Equal("Thanks", row.Feedback);
    }

    [Fact]
    public async Task webhook_requires_the_secret_and_processes_start_updates()
    {
        await using var webhookHost = host.Host.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Telegram:PollingEnabled", "false");
            builder.UseSetting("Telegram:WebhookSecretToken", WebhookSecret);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ITelegramBotClient>();
                services.AddSingleton<RecordingTelegramBotClient>();
                services.AddSingleton<ITelegramBotClient>(provider =>
                    provider.GetRequiredService<RecordingTelegramBotClient>());
            });
        });
        using var client = webhookHost.CreateClient();
        var telegramUserId = Random.Shared.NextInt64(40_000_000_000, 49_000_000_000);
        var update = new
        {
            update_id = Random.Shared.NextInt64(1, int.MaxValue),
            message = new
            {
                message_id = 1,
                @from = new
                {
                    id = telegramUserId,
                    is_bot = false,
                    username = "webhook_reader",
                    first_name = "Webhook",
                    last_name = "Reader",
                    language_code = "vi"
                },
                chat = new { id = telegramUserId, type = "private" },
                text = "/start"
            }
        };

        using (var unauthorizedResponse = await client.PostAsJsonAsync(
            "/webhooks/telegram",
            update))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedResponse.StatusCode);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/webhooks/telegram")
        {
            Content = JsonContent.Create(update)
        };
        request.Headers.Add(
            "X-Telegram-Bot-Api-Secret-Token",
            WebhookSecret);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var scope = webhookHost.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var subscription = await db.TelegramSubscriptions.SingleAsync(item =>
            item.TelegramUserId == telegramUserId);
        Assert.True(subscription.IsActive);
        Assert.Equal("webhook_reader", subscription.TelegramUsername);

        var botClient = webhookHost.Services.GetRequiredService<RecordingTelegramBotClient>();
        var sentMessage = Assert.Single(botClient.SentMessages);
        Assert.Equal(telegramUserId, sentMessage.ChatId);
        Assert.Contains("Đăng ký thành công", sentMessage.Text);
    }

    private sealed class RecordingTelegramBotClient : ITelegramBotClient
    {
        public ConcurrentQueue<SentTelegramMessage> SentMessages { get; } = new();

        public Task<IReadOnlyList<TelegramBotUpdate>> GetUpdatesAsync(
            long offset,
            int timeoutSeconds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TelegramBotUpdate>>([]);

        public Task<long> SendMessageAsync(
            long telegramUserId,
            string text,
            CancellationToken cancellationToken = default)
        {
            SentMessages.Enqueue(new SentTelegramMessage(telegramUserId, text));
            return Task.FromResult(123L);
        }
    }

    private sealed record SentTelegramMessage(long ChatId, string Text);
}
