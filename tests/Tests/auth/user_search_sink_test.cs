using Auth.Domain.Entities;
using Auth.Infrastructure.Persistence;
using Auth.Infrastructure.Sinks;
using Auth.Infrastructure.Sinks.Avro;
using Elasticsearch;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class user_search_sink_test(host_auth host)
{
    [Fact]
    public async Task role_change_rebuilds_every_user_assigned_to_role()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IUserSearchService>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var role = new Auth.Domain.Entities.RoleEntity
        {
            Code = $"role_{suffix}",
            Name = "Editors",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var user = new UserEntity
        {
            Email = $"sink_{suffix}@x.com",
            Username = $"sink_{suffix}",
            DisplayName = "Sink UserEntity",
            PasswordHash = "hash",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.AddRange(role, user);
        await db.SaveChangesAsync();
        db.UserRoles.Add(new UserRoleEntity { UserId = user.Id, RoleId = role.Id, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var aggregate = (await service.GetAggregateDataAsync(new UserCdcEvent
        {
            RoleId = role.Id,
            ActionType = UserActionType.Update
        })).ToArray();

        var document = Assert.Single(aggregate);
        Assert.Equal(user.Id, document.Key.Id);
        Assert.NotNull(document.Value);
        Assert.Equal([role.Id], document.Value.RoleIds);
        Assert.Equal([role.Code], document.Value.RoleCodes);
    }

    [Fact]
    public async Task indexed_user_can_be_found_by_id()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IUserSearchService>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var user = new UserEntity
        {
            Email = $"index_{suffix}@x.com",
            Username = $"index_{suffix}",
            DisplayName = "Indexed UserEntity",
            PasswordHash = "hash",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var aggregate = await service.GetAggregateDataAsync(new UserCdcEvent
        {
            UserId = user.Id,
            ActionType = UserActionType.Create
        });
        await service.IndexToElsAsync(aggregate);
        await service.RefreshAsync();

        var result = await service.SearchAsync(new { query = ElasticsearchQuery.Ids([user.Id]) });

        Assert.Equal([user.Id], result.Ids);
    }

    [Fact]
    public async Task aggregate_includes_email_confirmation_and_last_login()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IUserSearchService>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var lastLoginAt = DateTime.UtcNow.AddMinutes(-5);
        lastLoginAt = lastLoginAt.AddTicks(-(lastLoginAt.Ticks % 10));
        var user = new UserEntity
        {
            Email = $"report_{suffix}@x.com",
            Username = $"report_{suffix}",
            DisplayName = "Reporting User",
            PasswordHash = "hash",
            IsActive = true,
            IsEmailConfirmed = true,
            LastLoginAt = lastLoginAt,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var aggregate = (await service.GetAggregateDataAsync(new UserCdcEvent
        {
            UserId = user.Id,
            ActionType = UserActionType.Update
        })).ToArray();

        var document = Assert.Single(aggregate).Value;
        Assert.NotNull(document);
        Assert.True(document.IsEmailConfirmed);
        Assert.Equal(lastLoginAt.Ticks, document.LastLoginAt);
    }
}
