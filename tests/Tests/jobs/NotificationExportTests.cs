using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Contracts.Protos.Jobs;
using Contracts.Protos.Notification;
using Jobs.Application.Exports;
using Jobs.Application.Interfaces;
using Jobs.Infrastructure.Persistence;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

[Collection("job_api")]
public sealed class NotificationExportTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(
        "newsletter-subscriptions",
        typeof(SubscriberProfile),
        "StreamNewsletterSubscriptions",
        7)]
    [InlineData(
        "telegram-subscriptions",
        typeof(TelegramSubscriberProfile),
        "StreamTelegramSubscriptions",
        12)]
    public void notification_export_definitions_are_registered(
        string key,
        Type responseType,
        string methodName,
        int columnCount)
    {
        var definition = new ExportDefinitionRegistry().Get(key);

        Assert.Equal(typeof(SubscriberParams), definition.RequestType);
        Assert.Equal(responseType, definition.ResponseType);
        Assert.Equal("notification", definition.Source);
        Assert.Equal("notification.NotificationExportGrpcService", definition.ServiceName);
        Assert.Equal(methodName, definition.MethodName);
        Assert.Equal(columnCount, definition.Columns.Count);
        if (key == "telegram-subscriptions")
        {
            Assert.Equal("UserName", Assert.Single(
                definition.Columns,
                column => column.Header == "Người dùng").Path);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task creates_notification_export_jobs_with_the_notification_source(
        bool newsletter)
    {
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new JobGrpcService.JobGrpcServiceClient(channel);
        var headers = new Metadata
        {
            { "authorization", $"Bearer {Token(host.Rsa)}" }
        };

        JobRecord created;
        if (newsletter)
        {
            created = await client.CreateNewsletterSubscriptionExportAsync(
                new NewsletterSubscriptionExportParams
                {
                    Search = "reader",
                    IsActive = true,
                    Format = "csv"
                },
                headers);
        }
        else
        {
            created = await client.CreateTelegramSubscriptionExportAsync(
                new TelegramSubscriptionExportParams
                {
                    Search = "telegram",
                    IsActive = false,
                    Format = "xlsx"
                },
                headers);
        }

        Assert.False(string.IsNullOrEmpty(created.Id));
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        var entity = await db.Jobs.SingleAsync(job => job.Id == long.Parse(created.Id));
        var request = ExportJobSerializer.Parse(entity);
        var expectedKey = newsletter
            ? "newsletter-subscriptions"
            : "telegram-subscriptions";
        var expectedMethod = newsletter
            ? "StreamNewsletterSubscriptions"
            : "StreamTelegramSubscriptions";
        Assert.Equal(expectedKey, request.Definition);
        Assert.Equal(expectedKey, request.ResourceType);
        Assert.Equal("notification", request.Source);
        Assert.Equal("http://localhost:5004", request.SourceUrl);
        Assert.Equal(expectedMethod, request.MethodName);
        var filters = JsonParser.Default.Parse<SubscriberParams>(request.RequestJson);
        Assert.Equal(newsletter ? "reader" : "telegram", filters.Search);
        Assert.Equal(newsletter, filters.IsActive);
    }

    private static string Token(RSA rsa) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "app-auth",
            "app-services",
            [
                new Claim(ClaimTypes.NameIdentifier, "42"),
                new Claim("perm", "notifications:1")
            ],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(
                new RsaSecurityKey(rsa),
                SecurityAlgorithms.RsaSha256)));
}
