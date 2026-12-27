using Auth.Infrastructure.Persistence;
using Contracts.Configurations;
using Contracts.Protos.Imports;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public sealed class import_destination_test(host_auth host)
{
    [Fact]
    public async Task Replays_an_acknowledged_batch_and_rejects_conflicting_content()
    {
        var code = $"import-{Guid.NewGuid():N}";
        var request = Batch(0, new RoleImportRow
        {
            RowNumber = 2,
            Code = code,
            Name = "Imported role"
        });
        var client = Client();

        var first = await client.ImportRolesAsync(request, Headers());
        var replay = await client.ImportRolesAsync(request, Headers());
        var conflict = await client.ImportRolesAsync(Batch(0, new RoleImportRow
        {
            RowNumber = 2,
            Code = code,
            Name = "Different content"
        }, request.Context.JobId), Headers());

        Assert.True(first.Result.Success);
        Assert.Equal(1, first.Created);
        Assert.False(first.Replayed);
        Assert.True(replay.Result.Success);
        Assert.True(replay.Replayed);
        Assert.False(conflict.Result.Success);
        Assert.Equal("import_batch_conflict", Assert.Single(conflict.Result.Errors).Code);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        Assert.Equal(1, await db.Roles.IgnoreQueryFilters().CountAsync(role => role.Code == code));
        Assert.Equal(1, await db.ImportBatchReceipts.CountAsync(receipt =>
            receipt.JobId == request.Context.JobId && receipt.BatchIndex == 0 && receipt.ResourceType == "roles"));
    }

    [Fact]
    public async Task Continue_processes_rows_after_validation_errors()
    {
        var code = $"continue-{Guid.NewGuid():N}";
        var request = Batch(
            0,
            new RoleImportRow { RowNumber = 2, Code = string.Empty, Name = "Invalid" },
            new RoleImportRow { RowNumber = 3, Code = code, Name = "Valid" });

        var result = await Client().ImportRolesAsync(request, Headers());

        Assert.True(result.Result.Success);
        Assert.Equal(2, result.Processed);
        Assert.Equal(1, result.Created);
        Assert.Equal(1, result.Failed);
        Assert.Equal(0, result.Skipped);
    }

    [Fact]
    public async Task Imports_multiple_valid_rows_in_one_batch()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var request = Batch(
            0,
            new RoleImportRow { RowNumber = 2, Code = $"batch-a-{suffix}", Name = $"Batch A {suffix}" },
            new RoleImportRow { RowNumber = 3, Code = $"batch-b-{suffix}", Name = $"Batch B {suffix}" });

        var result = await Client().ImportRolesAsync(request, Headers());

        Assert.True(result.Result.Success);
        Assert.Equal(2, result.Processed);
        Assert.Equal(2, result.Created);
        Assert.Equal(0, result.Failed);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        Assert.Equal(2, await db.Roles.IgnoreQueryFilters().CountAsync(role =>
            role.Code == $"batch-a-{suffix}" || role.Code == $"batch-b-{suffix}"));
    }

    [Fact]
    public async Task New_user_can_be_imported_inactive_without_roles()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var request = new UserImportBatch
        {
            Context = new ImportBatchContext
            {
                JobId = Random.Shared.NextInt64(1, long.MaxValue),
                BatchIndex = 0,
                Mode = "continue",
                RequestedBy = 42
            }
        };
        request.Rows.Add(new UserImportRow
        {
            RowNumber = 2,
            Email = $"{suffix}@example.com",
            Username = $"user-{suffix}",
            DisplayName = "Inactive import",
            Password = "Password123!",
            IsActive = false
        });

        var result = await Client().ImportUsersAsync(request, Headers());

        Assert.True(result.Result.Success);
        Assert.Equal(1, result.Created);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var user = await db.Users.IgnoreQueryFilters()
            .SingleAsync(item => item.Username == $"user-{suffix}");
        Assert.False(user.IsActive);
        Assert.False(await db.UserRoles.AnyAsync(item => item.UserId == user.Id));
    }

    private AuthImportGrpcService.AuthImportGrpcServiceClient Client()
    {
        var channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
        {
            HttpHandler = host.Host.Server.CreateHandler()
        });
        return new AuthImportGrpcService.AuthImportGrpcServiceClient(channel);
    }

    private static Metadata Headers() =>
        new() { { ExportSourceOptions.KeyHeader, TestSecurityConfiguration.ExportServiceKey } };

    private static RoleImportBatch Batch(
        int batchIndex,
        RoleImportRow row,
        long? jobId = null) => Batch(batchIndex, [row], jobId);

    private static RoleImportBatch Batch(
        int batchIndex,
        IEnumerable<RoleImportRow> rows,
        long? jobId = null)
    {
        var request = new RoleImportBatch
        {
            Context = new ImportBatchContext
            {
                JobId = jobId ?? Random.Shared.NextInt64(1, long.MaxValue),
                BatchIndex = batchIndex,
                Mode = "continue",
                RequestedBy = 42
            }
        };
        request.Rows.AddRange(rows);
        return request;
    }

    private static RoleImportBatch Batch(
        int batchIndex,
        RoleImportRow first,
        RoleImportRow second) => Batch(batchIndex, [first, second]);
}
