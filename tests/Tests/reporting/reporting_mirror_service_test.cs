using Confluent.Kafka;
using Kafka.Sink.Serialization.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Domain.Entities;
using Reporting.Infrastructure.Persistence;
using Reporting.Infrastructure.Projections;
using ReportingRole = Auth.Infrastructure.Sinks.Avro.Role;

namespace Tests;

[Collection("reporting_api")]
public sealed class reporting_mirror_service_test(host_reporting host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task value_message_inserts_a_row()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ReportingMirrorService<ReportRoleEntity>>();

        await service.ApplyAsync([Value(1, "Admin")], Map, CancellationToken.None);

        var role = await context.Roles.SingleAsync();
        Assert.Equal(1, role.Id);
        Assert.Equal("Admin", role.Name);
    }

    [Fact]
    public async Task newer_value_replaces_the_existing_row()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        context.Roles.Add(new ReportRoleEntity { Id = 1, Code = "admin", Name = "Old" });
        await context.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<ReportingMirrorService<ReportRoleEntity>>();

        await service.ApplyAsync([Value(1, "New")], Map, CancellationToken.None);

        var role = await context.Roles.SingleAsync();
        Assert.Equal("New", role.Name);
    }

    [Fact]
    public async Task tombstone_deletes_the_row_by_message_key()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        context.Roles.Add(new ReportRoleEntity { Id = 7, Code = "editor", Name = "Editor" });
        await context.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<ReportingMirrorService<ReportRoleEntity>>();

        await service.ApplyAsync([Delete(7)], Map, CancellationToken.None);

        Assert.Empty(await context.Roles.ToListAsync());
    }

    [Fact]
    public async Task messages_for_the_same_key_are_applied_in_batch_order()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ReportingMirrorService<ReportRoleEntity>>();

        await service.ApplyAsync(
            [Value(3, "First"), Delete(3), Value(3, "Last")],
            Map,
            CancellationToken.None);

        var role = await context.Roles.SingleAsync();
        Assert.Equal("Last", role.Name);
    }

    [Fact]
    public async Task persisted_delete_followed_by_value_restores_the_row()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        context.Roles.Add(new ReportRoleEntity { Id = 4, Code = "old", Name = "Old" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var service = scope.ServiceProvider.GetRequiredService<ReportingMirrorService<ReportRoleEntity>>();

        await service.ApplyAsync(
            [Delete(4), Value(4, "Restored")],
            Map,
            CancellationToken.None);

        var role = await context.Roles.SingleAsync();
        Assert.Equal("Restored", role.Name);
    }

    [Fact]
    public async Task value_updates_followed_by_tombstone_end_deleted()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ReportingMirrorService<ReportRoleEntity>>();

        await service.ApplyAsync(
            [Value(10, "Created"), Value(10, "Updated"), Delete(10)],
            Map,
            CancellationToken.None);

        Assert.Empty(await context.Roles.ToListAsync());
    }

    [Fact]
    public async Task replaying_the_same_value_is_idempotent()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ReportingMirrorService<ReportRoleEntity>>();

        await service.ApplyAsync([Value(5, "Reader")], Map, CancellationToken.None);
        await service.ApplyAsync([Value(5, "Reader")], Map, CancellationToken.None);

        var role = Assert.Single(await context.Roles.ToListAsync());
        Assert.Equal(5, role.Id);
        Assert.Equal("Reader", role.Name);
    }

    [Fact]
    public async Task missing_tombstone_is_a_no_op_and_does_not_block_the_batch()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ReportingMirrorService<ReportRoleEntity>>();

        await service.ApplyAsync(
            [Delete(404), Value(6, "Author")],
            Map,
            CancellationToken.None);

        var role = Assert.Single(await context.Roles.ToListAsync());
        Assert.Equal(6, role.Id);
    }

    [Fact]
    public async Task different_ids_are_applied_independently_in_one_batch()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        context.Roles.AddRange(
            new ReportRoleEntity { Id = 1, Code = "one", Name = "One" },
            new ReportRoleEntity { Id = 2, Code = "two", Name = "Two" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var service = scope.ServiceProvider.GetRequiredService<ReportingMirrorService<ReportRoleEntity>>();

        await service.ApplyAsync(
            [Value(1, "Updated"), Delete(2), Value(3, "Created")],
            Map,
            CancellationToken.None);

        var roles = await context.Roles.OrderBy(role => role.Id).ToListAsync();
        Assert.Collection(
            roles,
            role =>
            {
                Assert.Equal(1, role.Id);
                Assert.Equal("Updated", role.Name);
            },
            role =>
            {
                Assert.Equal(3, role.Id);
                Assert.Equal("Created", role.Name);
            });
    }

    [Fact]
    public async Task successful_batch_clears_the_long_lived_context_tracker()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ReportingMirrorService<ReportRoleEntity>>();

        await service.ApplyAsync([Value(8, "Operator")], Map, CancellationToken.None);

        Assert.Empty(context.ChangeTracker.Entries());
    }

    private static ReportRoleEntity Map(ReportingRole value) => new()
    {
        Id = value.Id,
        Code = $"role-{value.Id}",
        Name = value.Name
    };

    private static ConsumeResult<EntityKey, ReportingRole> Value(long id, string name)
    {
        var value = new ReportingRole { Id = id, Name = name };
        return new ConsumeResult<EntityKey, ReportingRole>
        {
            Topic = "auth.Roles",
            Message = new Message<EntityKey, ReportingRole>
            {
                Key = new EntityKey { Id = id },
                Value = value
            }
        };
    }

    private static ConsumeResult<EntityKey, ReportingRole> Delete(long id) =>
        new()
        {
            Topic = "auth.Roles",
            Message = new Message<EntityKey, ReportingRole>
            {
                Key = new EntityKey { Id = id },
                Value = null!
            }
        };
}
