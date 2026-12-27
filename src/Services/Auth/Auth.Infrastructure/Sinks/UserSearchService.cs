using Auth.Domain.Entities;
using Auth.Infrastructure.Persistence;
using Auth.Infrastructure.Sinks.Avro;
using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Auth.Infrastructure.Sinks;

public sealed class UserSearchService(
    AuthDbContext dbContext,
    IElasticsearchClient elasticsearchClient,
    IConfiguration configuration) : IUserSearchService
{
    private static readonly object UserIndexDefinition = ElasticsearchIndexDefinition.Create(
        new Dictionary<string, object?>
        {
            ["id"] = ElasticsearchFields.Long(),
            ["email"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixLongAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?> { ["keyword"] = ElasticsearchFields.Keyword(ignoreAbove: null) }),
            ["username"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixShortAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?> { ["keyword"] = ElasticsearchFields.Keyword(ignoreAbove: null) }),
            ["displayName"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixLongAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?> { ["keyword"] = ElasticsearchFields.Keyword() }),
            ["bio"] = ElasticsearchFields.Text(),
            ["isActive"] = ElasticsearchFields.Boolean(),
            ["isEmailConfirmed"] = ElasticsearchFields.Boolean(),
            ["lastLoginAt"] = ElasticsearchFields.Date(),
            ["roleIds"] = ElasticsearchFields.Long(),
            ["roleCodes"] = ElasticsearchFields.Keyword(ignoreAbove: null),
            ["roleNames"] = ElasticsearchFields.Text(),
            ["createdAt"] = ElasticsearchFields.Date(),
            ["updatedAt"] = ElasticsearchFields.Date(),
            ["followers"] = ElasticsearchFields.Nested(new Dictionary<string, object?>
            {
                ["userId"] = ElasticsearchFields.Long(),
                ["createdAt"] = ElasticsearchFields.Date()
            })
        });

    private readonly string indexName = configuration["UserSearch:Index"] ?? "users";

    public Task EnsureCreatedAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.EnsureCreatedAsync(indexName, UserIndexDefinition, cancellationToken);

    public Task EnsureDeletedAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.EnsureDeletedAsync(indexName, cancellationToken);

    public Task RefreshAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.RefreshAsync(indexName, cancellationToken);

    public Task<ElasticsearchSearchResult> SearchAsync(
        object body,
        object? routing = null,
        CancellationToken cancellationToken = default) =>
        elasticsearchClient.SearchAsync(indexName, body, routing, cancellationToken);

    public async Task<IEnumerable<(EntityKey Key, UserSearch? Value)>> GetAggregateDataAsync(long? sinceId, int size)
    {
        var events = await dbContext.Users
            .AsNoTracking()
            .Where(user => sinceId == null || user.Id < sinceId)
            .OrderByDescending(user => user.Id)
            .Take(size)
            .Select(user => new UserCdcEvent
            {
                UserId = user.Id,
                IsDeleted = user.DeletedAt != null,
                ActionType = UserActionType.Init
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, UserSearch? Value)>> GetAggregateDataAsync(
        params UserCdcEvent[] events) => await EnrichAsync(events).ToArrayAsync();

    public Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, UserSearch? Value)> data)
    {
        var operations = data.Select(item => item.Value is null
            ? ElasticsearchBulkOperation.Delete(indexName, item.Key.Id)
            : ElasticsearchBulkOperation.IndexDocument(indexName, item.Value.Id, new
            {
                id = item.Value.Id,
                email = item.Value.Email,
                username = item.Value.Username,
                displayName = item.Value.DisplayName,
                bio = item.Value.Bio,
                isActive = item.Value.IsActive,
                isEmailConfirmed = item.Value.IsEmailConfirmed,
                lastLoginAt = item.Value.LastLoginAt.HasValue
                    ? new DateTime(item.Value.LastLoginAt.Value, DateTimeKind.Utc)
                    : (DateTime?)null,
                roleIds = item.Value.RoleIds,
                roleCodes = item.Value.RoleCodes,
                roleNames = item.Value.RoleNames,
                followers = (item.Value.Followers ?? []).Select(follower => new
                {
                    userId = follower.UserId,
                    createdAt = new DateTime(follower.CreatedAt, DateTimeKind.Utc)
                }),
                createdAt = new DateTime(item.Value.CreatedAt, DateTimeKind.Utc),
                updatedAt = new DateTime(item.Value.UpdatedAt, DateTimeKind.Utc)
            })).ToArray();

        return elasticsearchClient.BulkAsync(operations);
    }

    private async IAsyncEnumerable<(EntityKey Key, UserSearch? Value)> EnrichAsync(params UserCdcEvent[] events)
    {
        if (events.Length == 0)
            yield break;

        var deletedIds = events.Where(item => item.IsDeleted).Select(item => item.UserId).ToHashSet();

        foreach (var deletedId in deletedIds)
            yield return (new EntityKey { Id = deletedId }, null);

        var roleIds = events.Where(item => item.RoleId.HasValue).Select(item => item.RoleId!.Value).Distinct().ToArray();
        var affectedRoleUserIds = roleIds.Length == 0
            ? []
            : await dbContext.UserRoles.AsNoTracking()
                .Where(userRole => roleIds.Contains(userRole.RoleId))
                .Select(userRole => userRole.UserId)
                .Distinct()
                .ToArrayAsync();
        var userIds = events
            .Where(item => !item.IsDeleted && item.UserId > 0)
            .Select(item => item.UserId)
            .Concat(affectedRoleUserIds)
            .Where(id => !deletedIds.Contains(id))
            .Distinct()
            .ToArray();
        if (userIds.Length == 0)
            yield break;

        var users = await dbContext.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .Include(user => user.UserRoles)
                .ThenInclude(userRole => userRole.Role)
            .ToListAsync();

        var followers = await dbContext.UserFollows.AsNoTracking()
            .Where(follow => userIds.Contains(follow.FollowingId))
            .ToListAsync();
        foreach (var user in users)
        {
            var document = BuildDocument(user, followers, events);
            yield return (new EntityKey { Id = user.Id }, document);
        }

    }

    private static UserSearch BuildDocument(UserEntity user, List<UserFollowEntity> followers, UserCdcEvent[] events)
    {
        var activeRoles = user.UserRoles
            .Select(userRole => userRole.Role)
            .Where(role => role is not null && role.DeletedAt == null && role.IsActive)
            .OrderBy(role => role.Id)
            .ToArray();
        var actionType = events.Any(item => item.UserId == user.Id && item.ActionType == UserActionType.Create)
            ? UserActionType.Create
            : events.Any(item => item.ActionType == UserActionType.Init)
                ? UserActionType.Init
                : UserActionType.Update;
        var followersByUser = followers.ToLookup(follow => follow.FollowingId);

        return new UserSearch
        {
            Id = user.Id,
            Email = user.Email,
            Username = user.Username,
            DisplayName = user.DisplayName,
            Bio = user.Bio,
            IsActive = user.IsActive,
            IsEmailConfirmed = user.IsEmailConfirmed,
            LastLoginAt = user.LastLoginAt?.Ticks,
            CreatedAt = user.CreatedAt.Ticks,
            UpdatedAt = user.UpdatedAt.Ticks,
            RoleIds = [.. activeRoles.Select(role => role.Id)],
            RoleCodes = [.. activeRoles.Select(role => role.Code)],
            RoleNames = [.. activeRoles.Select(role => role.Name)],
            ActionType = actionType,
            Followers = followersByUser[user.Id].Select(follow => new UserFollower
            {
                UserId = follow.FollowerId,
                CreatedAt = follow.CreatedAt.Ticks
            }).ToList()
        };
    }
}
