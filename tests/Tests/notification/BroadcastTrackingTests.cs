extern alias NotificationGrpc;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using Contracts.Protos.Notification;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Notification.Application.Services;
using Notification.Infrastructure.Messaging;
using Notification.Infrastructure.Persistence;
using NotificationGrpc::Notification.Grpc.Services;

namespace Tests;

[Collection("notification_api")]
public class BroadcastTrackingRpcTests(host_notification host)
{
    [Fact]
    public async Task Opens_from_an_unsuccessful_attempt_do_not_appear_in_the_report_or_its_retry()
    {
        const long campaign = 1004;
        await using var scope = host.Host.Services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<BroadcastDeliverySender>();
        var tracking = scope.ServiceProvider.GetRequiredService<BroadcastTrackingService>();
        await Assert.ThrowsAsync<IOException>(() => sender.SendAsync(campaign, 1, null, "<p>News</p>", async html =>
        {
            var document = new HtmlAgilityPack.HtmlDocument();
            document.LoadHtml(html);
            var pixel = new Uri(Assert.Single(document.DocumentNode.Descendants("img")).Attributes["src"].Value);
            await host.Client.GetByteArrayAsync(pixel.PathAndQuery);
            Assert.Empty((await tracking.GetAsync(campaign, default)).Days);
            throw new IOException("SMTP failed");
        }));
        var failed = await tracking.GetAsync(campaign, default);
        Assert.Empty(failed.Days);
        Assert.Equal(0, Assert.Single(failed.Recipients).Opens);
        await sender.SendAsync(campaign, 1, null, "<p>News</p>", _ => Task.FromResult<long?>(null));
        var retry = await tracking.GetAsync(campaign, default);
        Assert.Empty(retry.Days);
        Assert.Equal(0, Assert.Single(retry.Recipients).Opens);
    }

    [Fact]
    public async Task Tracking_rpc_requires_notifications_read_and_returns_only_the_requested_campaign()
    {
        using var channel = GrpcChannel.ForAddress("http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new NotificationGrpcService.NotificationGrpcServiceClient(channel);
        const long campaign = 9_007_199_254_740_993L;
        var lookup = new BroadcastTrackingLookup { Id = campaign.ToString() };
        await using var scope = host.Host.Services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<BroadcastDeliverySender>();
        await sender.SendAsync(campaign, 1, null, "<p>Hello</p>", _ => Task.FromResult<long?>(null));

        var anonymous = await Assert.ThrowsAsync<RpcException>(async () =>
            await client.GetBroadcastTrackingAsync(lookup));
        Assert.Equal(StatusCode.Unauthenticated, anonymous.StatusCode);
        var denied = await Assert.ThrowsAsync<RpcException>(async () =>
            await client.GetBroadcastTrackingAsync(lookup, Headers("notifications:4")));
        Assert.Equal(StatusCode.PermissionDenied, denied.StatusCode);
        var report = await client.GetBroadcastTrackingAsync(lookup, Headers("notifications:1"));
        Assert.Equal("sent", Assert.Single(report.Recipients).Status);
        var invalid = await client.GetBroadcastTrackingAsync(new BroadcastTrackingLookup { Id = "0" },
            Headers("notifications:1"));
        Assert.Equal(400, invalid.Result.StatusCode);
    }

    private static Metadata Headers(string permission)
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(TestSecurityConfiguration.JwtPrivateKey);
        var key = new RsaSecurityKey(rsa)
        {
            CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false }
        };
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "app-auth", "app-services",
            [new Claim(ClaimTypes.NameIdentifier, "42"), new Claim("perm", permission)],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.RsaSha256)));
        return new Metadata { { "authorization", $"Bearer {token}" } };
    }
}

public class BroadcastTrackingTests
{
    private static readonly BroadcastLinkCodec Codec = new(new string('k', 32));

    [Theory]
    [InlineData(1L)]
    [InlineData(9_007_199_254_740_993L)]
    [InlineData(long.MaxValue)]
    public void Public_code_round_trips_one_long_and_rejects_modified_links(long deliveryId)
    {
        var code = Codec.Encode(deliveryId);
        var otherInstance = new BroadcastLinkCodec(new string('k', 32));
        Assert.True(otherInstance.TryDecode(code, out var actual));
        Assert.Equal(deliveryId, actual);
        Assert.False(Codec.TryDecode(deliveryId.ToString(), out _));
        Assert.False(Codec.TryDecode(code[..^1] + (code[^1] == 'a' ? 'b' : 'a'), out _));
        Assert.False(new BroadcastLinkCodec(new string('z', 32)).TryDecode(code, out _));
    }

    [Fact]
    public void Deliveries_use_database_generated_bigint_keys_and_interactions_reference_them()
    {
        using var db = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>()
            .UseNpgsql("Host=localhost;Database=notification").Options);
        var delivery = db.Model.FindEntityType(typeof(Notification.Domain.Entities.BroadcastDelivery))!;
        var key = Assert.Single(delivery.FindPrimaryKey()!.Properties);
        Assert.Equal(typeof(long), key.ClrType);
        Assert.Equal("id", key.GetColumnName());
        Assert.Equal(Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAdd, key.ValueGenerated);
        var interaction = db.Model.FindEntityType(typeof(Notification.Domain.Entities.BroadcastInteraction))!;
        var fk = Assert.Single(interaction.GetForeignKeys());
        Assert.Equal("delivery_id", Assert.Single(fk.Properties).GetColumnName());
        Assert.Equal(key, Assert.Single(fk.PrincipalKey.Properties));
    }

    [Fact]
    public async Task Invalid_tracking_key_cannot_reserve_or_send_a_delivery()
    {
        await using var db = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var sender = new BroadcastDeliverySender(db, "https://blog.test", Codec);
        static Task<long?> UnexpectedSend(string _) => throw new InvalidOperationException("Unexpected send");

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            sender.SendAsync(0, 1, null, "Email", UnexpectedSend));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            sender.SendAsync(42, 0, 42, "Telegram", UnexpectedSend));
        Assert.Empty(await db.BroadcastDeliveries.ToListAsync());
    }

    [Fact]
    public async Task Email_tracks_opens_clicks_and_one_feedback_without_exposing_addresses()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        var database = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<NotificationDbContext>(o => o.UseInMemoryDatabase(database));
        builder.Services.AddScoped<BroadcastTrackingService>();
        builder.Services.AddSingleton(Codec);
        builder.Services.AddSingleton<Contracts.Common.ISiteSettingsReader, TestSiteSettings>();
        await using var app = builder.Build();
        app.MapBroadcastTracking();
        await app.StartAsync();
        using var client = app.GetTestClient();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var tracking = scope.ServiceProvider.GetRequiredService<BroadcastTrackingService>();
        const long campaign = 42;
        var sender = new BroadcastDeliverySender(db, "https://blog.test", Codec);
        const string body = """<a href="https://blog.test/story?a=1&amp;b=2">Story</a><a href='mailto:a@b.test'>Mail</a>""";
        string? rendered = null;
        await sender.SendAsync(campaign, 1, null, body, text => {
            rendered = text;
            return Task.FromResult<long?>(null);
        });
        await sender.SendAsync(campaign, 1, null, body, _ => throw new Exception("duplicate"));
        var delivery = await db.BroadcastDeliveries.SingleAsync();
        Assert.True(delivery.Id > 0);
        var path = $"/b/{Codec.Encode(delivery.Id)}";
        Assert.Contains($"https://blog.test{path}/open.gif", rendered);
        Assert.Contains($"{path}/c/0", rendered);
        Assert.Contains($"{path}/feedback", rendered);
        Assert.Contains("mailto:a@b.test", rendered);
        for (var i = 0; i < 2; i++)
        {
            using var image = await client.GetAsync(path + "/open.gif");
            Assert.Equal("image/gif", image.Content.Headers.ContentType?.MediaType);
            using var click = await client.GetAsync(path + "/c/0?url=https://wrong.test");
            Assert.Equal(HttpStatusCode.Found, click.StatusCode);
            Assert.Equal("https://blog.test/story?a=1&b=2", click.Headers.Location?.AbsoluteUri);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path + "/c/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/b/{delivery.Id}/feedback")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path + "x/c/0")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path + "x/open.gif")).StatusCode);
        Assert.True((await client.GetAsync(path + "/feedback")).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(path + "/feedback",
            new FormUrlEncodedContent(new Dictionary<string,string>{{"rating","6"}}))).StatusCode);
        for (var i = 0; i < 2; i++)
            await client.PostAsync(path + "/feedback", new FormUrlEncodedContent(
                new Dictionary<string,string>{{"rating","4"},{"comment","Thanks"}}));

        var report = await tracking.GetAsync(campaign, default);
        var row = Assert.Single(report.Recipients);
        Assert.Equal("sent", row.Status);
        Assert.Equal(2, row.Opens);
        Assert.Equal(2, row.Clicks);
        Assert.Equal(1, row.Replies);
        Assert.Equal(4, row.Rating);
        Assert.Equal("Thanks", row.Feedback);
        Assert.Equal(2, Assert.Single(report.Links).Clicks);
        Assert.Equal(2, report.Days.Sum(day => day.Opens));
        Assert.Equal(2, report.Days.Sum(day => day.Clicks));
        Assert.Equal(1, report.Days.Sum(day => day.Replies));
        Assert.Empty((await tracking.GetAsync(campaign + 1, default)).Recipients);
    }

    [Fact]
    public async Task Missing_origin_and_long_telegram_messages_preserve_the_original_text()
    {
        await using var db = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        const long campaign = 42;
        var body = new string('a', 4072) + " https://example.com";
        foreach (var origin in new[] { "", "https://blog.test" })
        {
            var sender = new BroadcastDeliverySender(db, origin, Codec);
            await sender.SendAsync(campaign, origin.Length + 1, 77, body, text =>
            {
                Assert.Equal(body, text);
                return Task.FromResult<long?>(origin.Length + 1);
            });
        }
        var report = await new BroadcastTrackingService(db).GetAsync(campaign, default);
        Assert.Empty(report.Links);
        Assert.All(report.Recipients, row => Assert.False(row.WebTracking));
    }

    [Fact]
    public async Task Telegram_replies_must_match_chat_and_message_and_survive_replay()
    {
        await using var db = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        const long campaign = 42;
        var sender = new BroadcastDeliverySender(db, "https://blog.test", Codec);
        var tracking = new BroadcastTrackingService(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(campaign, 2, 20, "text",
            _ => throw new InvalidOperationException()));
        Assert.Equal("failed", Assert.Single((await tracking.GetAsync(campaign, default)).Recipients).Status);
        var reservedId = (await db.BroadcastDeliveries.SingleAsync()).Id;
        await sender.SendAsync(campaign, 2, 20, "See https://example.org/page.", text => {
            Assert.Contains($"https://blog.test/b/{Codec.Encode(reservedId)}/", text);
            Assert.EndsWith("/c/0.", text);
            return Task.FromResult<long?>(99);
        });
        await tracking.ReplyAsync(21, 99, 1, "Wrong chat", default);
        await tracking.ReplyAsync(20, 98, 2, "Wrong message", default);
        await tracking.ReplyAsync(20, 99, 3, "Great", default);
        await tracking.ReplyAsync(20, 99, 3, "Great", default);
        var row = Assert.Single((await tracking.GetAsync(campaign, default)).Recipients);
        Assert.Equal("sent", row.Status);
        Assert.Equal(1, row.Replies);
        Assert.Equal("Great", row.Feedback);
        Assert.Equal(0, row.Opens);
    }
}
