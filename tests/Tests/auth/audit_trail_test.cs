using Auth.Domain.Entities;
using Auth.Infrastructure.Persistence;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Contracts.Protos.Post;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public sealed class audit_trail_test(host_auth host)
{
    private GrpcChannel Channel => GrpcChannel.ForAddress(
        "http://localhost", new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });

    [Fact]
    public async Task a_change_is_recorded_with_its_author_and_without_secrets()
    {
        var actor = Random.Shared.NextInt64(1_000_000, long.MaxValue);
        var headers = TestAccessToken.Headers(TestAccessToken.FullAccess, actor);
        headers.Add(AuditInterceptor.ClientAddressHeader, "203.0.113.7");
        var users = new UserGrpcService.UserGrpcServiceClient(Channel);
        var name = $"audit_{Guid.NewGuid().ToString("N")[..10]}";

        var created = await users.CreateUserAsync(new UserCreation
        {
            Email = $"{name}@example.com", Username = name, DisplayName = name, Password = "very-secret-password"
        }, headers);
        // Neither reading nor a change that was refused.
        await users.GetUsersAsync(new UserParams(), headers);
        await users.DeleteUserAsync(new UserLookup { Id = long.MaxValue }, headers);

        var client = new AuthGrpcService.AuthGrpcServiceClient(Channel);
        var log = Assert.Single((await UntilAsync(
            () => client.ListAuditLogsAsync(new AuditLogQuery { ActorId = actor }, headers).ResponseAsync,
            answer => answer.Logs.Count > 0)).Logs);
        Assert.Equal(("CreateUser", "users", created.Id, "203.0.113.7"), (log.Action, log.Module, log.EntityId, log.IpAddress));
        Assert.Contains(name, log.Details);
        Assert.DoesNotContain("very-secret-password", log.Details);
    }

    [Fact]
    public async Task entries_of_other_services_need_the_key_and_are_stored_once()
    {
        var client = new AuditGrpcService.AuditGrpcServiceClient(Channel);
        var batch = new AuditEntryBatch
        {
            Entries = { new AuditEntry { EventId = Guid.NewGuid().ToString("N"), ActorId = 5, Action = "DeletePost", Module = "posts", EntityId = 9 } }
        };
        Assert.Equal(StatusCode.Unauthenticated,
            (await Assert.ThrowsAsync<RpcException>(() => client.RecordAuditEntriesAsync(batch).ResponseAsync)).StatusCode);
        var key = new Metadata { { ExportSourceOptions.KeyHeader, TestSecurityConfiguration.ExportServiceKey } };
        await client.RecordAuditEntriesAsync(batch, key);
        await client.RecordAuditEntriesAsync(batch, key);

        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        Assert.Equal(1, await db.AuditLogs.CountAsync(log => log.EventId == batch.Entries[0].EventId));
    }

    [Fact]
    public async Task the_log_needs_its_own_permission_and_can_be_filtered_and_paged()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var module = $"m{Guid.NewGuid():N}";
        for (var index = 0; index < 5; index++)
            db.AuditLogs.Add(new AuditLogEntity { Action = index == 0 ? "First" : "Later", Module = module, CreatedAt = DateTime.UtcNow.AddMinutes(index - 10) });
        await db.SaveChangesAsync();
        var client = new AuthGrpcService.AuthGrpcServiceClient(Channel);
        Assert.Equal(StatusCode.PermissionDenied, (await Assert.ThrowsAsync<RpcException>(() =>
            client.ListAuditLogsAsync(new AuditLogQuery(), TestAccessToken.Headers("settings:1")).ResponseAsync)).StatusCode);

        var headers = TestAccessToken.Headers("audit_logs:1");
        var page = await client.ListAuditLogsAsync(new AuditLogQuery { Module = module, Limit = 3 }, headers);
        var rest = await client.ListAuditLogsAsync(
            new AuditLogQuery { Module = module, Limit = 3, BeforeId = page.Logs[^1].Id }, headers);
        Assert.Equal((3, true, 2, false), (page.Logs.Count, page.HasMore, rest.Logs.Count, rest.HasMore));
        Assert.Equal("First", rest.Logs[^1].Action);
        Assert.Single((await client.ListAuditLogsAsync(new AuditLogQuery { Module = module, Action = "first" }, headers)).Logs);
        Assert.Equal(400, (await client.ListAuditLogsAsync(new AuditLogQuery { From = "yesterday" }, headers)).Result.StatusCode);
    }

    [Theory]
    [InlineData("/post.PostGrpcService/UpdatePost", "posts")]
    [InlineData("/post.PostGrpcService/RestorePost", "posts")]
    [InlineData("/post.PostGrpcService/ListDeletedPosts", null)]
    [InlineData("/post.PostGrpcService/GetPostRevision", null)]
    public void only_changes_are_recorded(string method, string? module) =>
        Assert.Equal(module, GrpcAuthorizationPolicy.AuditedModule(method));

    [Fact]
    public void details_leave_out_files_and_shorten_long_texts()
    {
        var details = AuditInterceptor.Describe(new PostCreation { Title = "Title", Content = new string('x', 5_000) });
        Assert.Contains("Title", details);
        Assert.True(details.Length < 600);
        Assert.DoesNotContain("QUJD", AuditInterceptor.Describe(new UserUpdate
        {
            Id = 1, AvatarFileContent = ByteString.CopyFromUtf8("ABC")
        }));
        Assert.DoesNotContain("123456", AuditInterceptor.Describe(new TwoFactorCode { Code = "123456" }));
    }

    private static async Task<T> UntilAsync<T>(Func<Task<T>> read, Func<T, bool> done)
    {
        for (var attempt = 0; ; attempt++)
        {
            var value = await read();
            if (done(value) || attempt == 50) return value;
            await Task.Delay(100);
        }
    }
}
