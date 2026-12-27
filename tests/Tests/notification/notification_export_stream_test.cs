extern alias NotificationGrpc;

using Contracts.Configurations;
using Contracts.Protos.Notification;
using Notification.Application.Interfaces;
using Notification.Domain.Entities;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Sinks;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("notification_api")]
public sealed class notification_export_stream_test(host_notification host)
{
    [Fact]
    public async Task newsletter_export_authenticates_and_streams_across_pages()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var searchService = scope.ServiceProvider
            .GetRequiredService<INewsletterSubscriptionSearchService>();
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var now = DateTime.UtcNow;
        var subscriptions = Enumerable.Range(0, 205)
            .Select(index => new NewsletterSubscriptionEntity
            {
                Email = $"export-{suffix}-{index:D3}@example.com",
                IsActive = true,
                SubscribedAt = now.AddSeconds(-index),
                CreatedAt = now.AddSeconds(-index),
                UpdatedAt = now.AddSeconds(-index)
            })
            .ToArray();
        db.NewsletterSubscriptions.AddRange(subscriptions);
        await db.SaveChangesAsync();
        var aggregate = await searchService.GetAggregateDataAsync(
            subscriptions.Select(subscription => new NewsletterSubscriptionCdcEvent
            {
                Id = subscription.Id
            }).ToArray());
        await searchService.IndexToElsAsync(aggregate);
        await searchService.RefreshAsync();

        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new NotificationExportGrpcService.NotificationExportGrpcServiceClient(channel);
        var headers = new Metadata
        {
            { ExportSourceOptions.KeyHeader, new string('k', 32) }
        };
        using var call = client.StreamNewsletterSubscriptions(
            new SubscriberParams { Search = suffix },
            headers);
        var rows = new List<SubscriberProfile>();
        await foreach (var row in call.ResponseStream.ReadAllAsync())
            rows.Add(row);

        Assert.Equal(205, rows.Count);
        Assert.All(rows, row => Assert.Contains(suffix, row.Email));
    }

    [Fact]
    public async Task telegram_export_rejects_an_invalid_service_key()
    {
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new NotificationExportGrpcService.NotificationExportGrpcServiceClient(channel);
        var headers = new Metadata
        {
            { ExportSourceOptions.KeyHeader, "invalid" }
        };
        using var call = client.StreamTelegramSubscriptions(new SubscriberParams(), headers);

        Assert.True(await call.ResponseStream.MoveNext());
        Assert.False(call.ResponseStream.Current.Result.Success);
        Assert.Equal(401, call.ResponseStream.Current.Result.StatusCode);
        Assert.False(await call.ResponseStream.MoveNext());
    }

    [Fact]
    public async Task telegram_export_returns_application_user_name()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var searchService = scope.ServiceProvider
            .GetRequiredService<ITelegramSubscriptionSearchService>();
        var marker = $"export_{Guid.NewGuid():N}";
        var userId = Random.Shared.NextInt64(60_000_000_000, 69_000_000_000);
        var now = DateTime.UtcNow;
        var subscription = new TelegramSubscriptionEntity
        {
            UserId = userId,
            TelegramUserId = Random.Shared.NextInt64(1_000_000_000, long.MaxValue),
            TelegramUsername = marker,
            FirstName = "Export",
            LastName = "Reader",
            LanguageCode = "vi",
            IsActive = true,
            SubscribedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.TelegramSubscriptions.Add(subscription);
        await db.SaveChangesAsync();
        var aggregate = await searchService.GetAggregateDataAsync(
            new TelegramSubscriptionCdcEvent { Id = subscription.Id });
        await searchService.IndexToElsAsync(aggregate);
        await searchService.RefreshAsync();

        var telegramService = scope.ServiceProvider
            .GetRequiredService<ITelegramApplicationService>();
        var catalog = (await telegramService.ListAsync(
            new SubscriberParams { Search = marker })).ShouldSucceed();
        Assert.Equal(
            $"User {userId}",
            Assert.Single(catalog.Subscribers, item => item.Id == subscription.Id).UserName);

        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new NotificationExportGrpcService.NotificationExportGrpcServiceClient(channel);
        using var call = client.StreamTelegramSubscriptions(
            new SubscriberParams { Search = marker },
            new Metadata { { ExportSourceOptions.KeyHeader, new string('k', 32) } });
        var rows = new List<TelegramSubscriberProfile>();
        await foreach (var row in call.ResponseStream.ReadAllAsync())
            rows.Add(row);

        Assert.Equal(
            $"User {userId}",
            Assert.Single(rows, row => row.Id == subscription.Id).UserName);
    }
}
