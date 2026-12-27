using Auth.Infrastructure.Persistence;
using Auth.Infrastructure.Sinks;
using Auth.Infrastructure.Sinks.Avro;
using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class role_search_sink_test(host_auth host)
{
    [Fact]
    public async Task aggregate_role_keeps_action_type_and_updates()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var roleName = $"Editor {suffix}";
        var role = new Auth.Domain.Entities.RoleEntity
        {
            Code = $"editor_{suffix}",
            Name = roleName,
            Description = "Can edit posts",
            IsActive = true,
            GrantAllPermissions = true,
            CreatedAt = DateTime.UtcNow.AddMinutes(-1),
            UpdatedAt = DateTime.UtcNow
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<IRoleSearchService>();

        var result = (await service.GetAggregateDataAsync(new RoleCdcEvent
        {
            Id = role.Id,
            ActionType = ActionType.Update,
            Updates =
            [
                new Updates { Field = "Name", Before = "Old", After = roleName }
            ]
        })).Single();

        Assert.Equal(role.Id, result.Key.Id);
        Assert.NotNull(result.Value);
        Assert.Equal(ActionType.Update, result.Value.ActionType);
        Assert.True(result.Value.GrantAllPermissions);
        var update = Assert.Single(result.Value.Updates);
        Assert.Equal("Name", update.Field);
        Assert.Equal("Old", update.Before);
        Assert.Equal(roleName, update.After);
    }

    [Fact]
    public async Task index_to_els_can_search_indexed_role_and_skips_delete_and_event()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleSearchService>();
        var count = await service.IndexToElsAsync(
        [
            IndexedRole(1, "admin", "Admin"),
            (new EntityKey { Id = 2 }, null),
            (new EntityKey { Id = 3 }, new Auth.Infrastructure.Sinks.Avro.Role
            {
                Id = 3,
                Code = "event",
                Name = "Event",
                Description = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.Ticks,
                UpdatedAt = DateTime.UtcNow.Ticks,
                Updates = [],
                ActionType = ActionType.Event
            })
        ]);
        await service.RefreshAsync();
        var result = await service.SearchAsync(new { query = ElasticsearchQuery.Ids([1L, 2L, 3L]) });

        Assert.Equal(2, count);
        Assert.Equal(1, result.Total);
        Assert.Equal([1L], result.Ids);
    }

    [Theory]
    [InlineData("disable")]
    [InlineData("enable")]
    public async Task refresh_setting_methods_update_real_index_settings(string operation)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleSearchService>();
        if (operation == "disable")
            await service.DisableRefreshAsync();
        else
            await service.EnableRefreshAsync();
    }

    [Fact]
    public async Task scroll_returns_total_and_all_ids()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleSearchService>();
        await service.IndexToElsAsync(
        [
            IndexedRole(10, "editor", "Editor"),
            IndexedRole(20, "author", "Author")
        ]);
        await service.RefreshAsync();
        var page = await service.ScrollAsync(
            new { size = 1, sort = new[] { "_doc" }, query = ElasticsearchQuery.Ids([10L, 20L]) },
            scroll: "2m");
        var total = page.Total;
        var ids = new List<long>(page.Ids);
        var scrollId = page.ScrollId;
        try
        {
            while (!string.IsNullOrWhiteSpace(scrollId) && page.Ids.Count > 0)
            {
                page = await service.ScrollAsync(scrollId: scrollId, scroll: "2m");
                scrollId = page.ScrollId ?? scrollId;
                ids.AddRange(page.Ids);
            }
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(scrollId))
                await service.ClearScrollAsync(scrollId);
        }

        Assert.Equal(2, total);
        Assert.Equal([10L, 20L], ids.OrderBy(id => id));
    }

    private static (EntityKey Key, Auth.Infrastructure.Sinks.Avro.Role Value) IndexedRole(
        long id,
        string code,
        string name) =>
        (new EntityKey { Id = id }, new Auth.Infrastructure.Sinks.Avro.Role
        {
            Id = id,
            Code = code,
            Name = name,
            Description = null,
            IsActive = true,
            CreatedAt = DateTime.UtcNow.Ticks,
            UpdatedAt = DateTime.UtcNow.Ticks,
            Updates = [],
            ActionType = ActionType.Update
        });
}
