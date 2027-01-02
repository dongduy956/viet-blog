using Auth.Application.Interfaces;
using Auth.Application.Services;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Persistence;
using Contracts.Interfaces;
using Contracts.Protos.Auth;
using Google.Protobuf;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class public_user_service_test(host_auth host)
{
    private static PublicUserQuery PublicUserQuery(
        string? Before = null,
        string? After = null,
        int Limit = 20,
        string? Search = null,
        List<long>? Ids = null)
    {
        var request = new PublicUserQuery
        {
            Before = Before ?? string.Empty,
            After = After ?? string.Empty,
            Limit = Limit,
            Search = Search ?? string.Empty
        };
        if (Ids != null) request.Ids.AddRange(Ids);
        return request;
    }

    private static CurrentUserUpdate UpdateCurrentUser(
        string? email,
        string? username,
        string? displayName,
        string? bio,
        byte[]? avatarFileContent,
        string? avatarFileName,
        string? avatarMimeType)
    {
        var request = new CurrentUserUpdate
        {
            AvatarFileContent = avatarFileContent == null ? ByteString.Empty : ByteString.CopyFrom(avatarFileContent),
            AvatarFileName = avatarFileName ?? string.Empty,
            AvatarMimeType = avatarMimeType ?? string.Empty
        };
        if (email != null) request.Email = email;
        if (username != null) request.Username = username;
        if (displayName != null) request.DisplayName = displayName;
        if (bio != null) request.Bio = bio;
        return request;
    }

    private static UpdateSettingItem Setting(
        string key,
        string value,
        string valueType,
        string? description,
        bool isPublic) => new()
        {
            Key = key,
            Value = value,
            ValueType = valueType,
            Description = description ?? string.Empty,
            IsPublic = isPublic
        };

    private static SettingUpdate SettingUpdate(IEnumerable<UpdateSettingItem> settings)
    {
        var request = new SettingUpdate();
        request.Settings.AddRange(settings);
        return request;
    }

    [Fact]
    public async Task public_profiles_by_id_use_one_avatar_batch_without_requiring_indexed_users()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var users = new[] { User(10), User(10), User(20), User(30) };
        users[2].IsActive = false;
        users[3].DeletedAt = DateTime.UtcNow;
        database.Users.AddRange(users);
        await database.SaveChangesAsync();
        var search = new RecordingUserSearch();
        var media = new RecordingMediaClient { Files = [new(10, "/10.png")] };
        var service = CreateUserService(scope.ServiceProvider, media, search);

        var result = (await service.ListPublicAsync(PublicUserQuery(
            Ids: [.. users.Select(user => user.Id), users[0].Id, long.MaxValue]))).ShouldSucceed();

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(users.Take(2).Select(user => user.Id).Order(), result.Users.Select(user => user.Id).Order());
        Assert.All(result.Users, profile => Assert.Equal("/10.png", profile.AvatarUrl));
        Assert.Equal(0, search.Calls);
        Assert.Equal(1, media.BatchCalls);
        Assert.Equal(0, media.SingleCalls);
        Assert.Equal([10L], media.FileIds);
    }

    [Fact]
    public async Task public_list_uses_elasticsearch_order_and_one_avatar_batch()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var users = new[] { User(10), User(20), User(10) };
        database.Users.AddRange(users);
        await database.SaveChangesAsync();
        database.UserFollows.AddRange(
            Follow(users[2].Id, users[0].Id),
            Follow(users[2].Id, users[1].Id));
        await database.SaveChangesAsync();
        var search = new RecordingUserSearch
        {
            Result = SearchTestResults.Page(users[1].Id, users[0].Id, users[2].Id) with { Hits = null }
        };
        var media = new RecordingMediaClient { Files = [new(10, "/10.png"), new(20, "/20.png")] };
        var service = CreateUserService(scope.ServiceProvider, media, search);

        var result = (await service.ListPublicAsync(PublicUserQuery(
            Limit: 2,
            Search: "User",
            Ids: users.Select(user => user.Id).ToList()))).ShouldSucceed();

        Assert.Equal([users[1].Id, users[0].Id], result.Users.Select(user => user.Id));
        Assert.Equal("/20.png", result.Users[0].AvatarUrl);
        Assert.Equal(1, result.Users[0].FollowerCount);
        Assert.NotNull(result.After);
        Assert.Empty(result.Before);
        Assert.Equal(1, search.Calls);
        Assert.Equal(1, media.BatchCalls);
        Assert.Equal(0, media.SingleCalls);
        Assert.Equal([10L, 20L], media.FileIds.Order());
        Assert.Equal(3, search.Request.GetProperty("size").GetInt32());
        Assert.Contains("isActive", search.Request.GetProperty("query").GetRawText());
        Assert.DoesNotContain("email", search.Request.GetProperty("query").GetRawText());
    }

    [Fact]
    public async Task public_cursor_pages_forward_and_backward_with_reversed_elasticsearch_sort()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var users = Enumerable.Range(0, 5).Select(_ => User()).ToArray();
        database.Users.AddRange(users);
        await database.SaveChangesAsync();
        var search = new RecordingUserSearch
        {
            Result = SearchTestResults.Page(users[4].Id, users[3].Id, users[2].Id) with { Hits = null }
        };
        var service = CreateUserService(scope.ServiceProvider, new RecordingMediaClient(), search);

        var first = (await service.ListPublicAsync(PublicUserQuery(Limit: 2))).ShouldSucceed();
        search.Result = SearchTestResults.Page(users[2].Id, users[1].Id, users[0].Id) with { Hits = null };
        var middle = (await service.ListPublicAsync(
            PublicUserQuery(After: first.After, Limit: 2))).ShouldSucceed();
        search.Result = SearchTestResults.Page(users[3].Id, users[4].Id) with { Hits = null };
        var previous = (await service.ListPublicAsync(
            PublicUserQuery(Before: middle.Before, Limit: 2))).ShouldSucceed();

        Assert.Equal([users[4].Id, users[3].Id], first.Users.Select(user => user.Id));
        Assert.Equal([users[2].Id, users[1].Id], middle.Users.Select(user => user.Id));
        Assert.Equal([users[4].Id, users[3].Id], previous.Users.Select(user => user.Id));
        Assert.Empty(previous.Before);
        Assert.NotNull(previous.After);
        var request = search.Request;
        Assert.Equal("asc", request.GetProperty("sort")[0].GetProperty("createdAt").GetProperty("order").GetString());
        Assert.False(request.TryGetProperty("search_after", out _));
        var query = request.GetProperty("query").GetRawText();
        Assert.Contains("\"gt\":", query);
        Assert.Contains($"\"gt\":{users[2].Id}", query);
    }

    [Fact]
    public async Task public_list_rejects_conflicting_cursors_and_bounds_limit()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var search = new RecordingUserSearch();
        var service = CreateUserService(scope.ServiceProvider, new RecordingMediaClient(), search);

        var failedResult = await service.ListPublicAsync(
            PublicUserQuery(Before: "before", After: "after"));
        failedResult.ShouldFail("Use either before or after, not both.");
        (await service.ListPublicAsync(PublicUserQuery(Limit: int.MaxValue))).ShouldSucceed();

        Assert.Equal(101, search.Request.GetProperty("size").GetInt32());
    }

    [Fact]
    public async Task avatar_batch_deduplicates_ids_and_handles_missing_files()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var users = new[] { User(10), User(10), User(30) };
        database.Users.AddRange(users);
        await database.SaveChangesAsync();
        var media = new RecordingMediaClient { Files = [new(10, "/10.png")] };
        var service = CreateUserService(
            scope.ServiceProvider,
            media,
            new RecordingUserSearch { Result = SearchTestResults.Page(users.Select(user => user.Id).ToArray()) });

        var result = (await service.ListPublicAsync(PublicUserQuery())).ShouldSucceed();

        Assert.Equal(1, media.BatchCalls);
        Assert.Equal([10L, 30L], media.FileIds.Order());
        Assert.Empty(result.Users.Single(user => user.Id == users[2].Id).AvatarUrl);
        Assert.Empty(result.After);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("username")]
    [InlineData("numeric")]
    public async Task get_public_supports_id_username_and_numeric_identifier(string identifier)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var target = User(10);
        var follower = User();
        database.Users.AddRange(target, follower);
        await database.SaveChangesAsync();
        database.UserFollows.Add(Follow(follower.Id, target.Id));
        await database.SaveChangesAsync();
        var media = new RecordingMediaClient { Files = [new(10, "/avatar.png")] };
        var service = CreateUserService(scope.ServiceProvider, media, new RecordingUserSearch());
        long? id = identifier == "id" ? target.Id : null;
        var username = identifier switch
        {
            "username" => target.Username,
            "numeric" => target.Id.ToString(),
            _ => null
        };

        var result = (await service.GetPublicAsync(new PublicUserLookup
        {
            Id = id ?? 0,
            Username = username ?? string.Empty
        })).ShouldSucceed();

        Assert.NotNull(result);
        Assert.Equal(target.Id, result.Id);
        Assert.Equal(target.Username, result.Username);
        Assert.Equal("/avatar.png", result.AvatarUrl);
        Assert.Equal(1, result.FollowerCount);
        Assert.Equal(0, result.FollowingCount);
    }

    [Fact]
    public async Task public_profiles_exclude_inactive_deleted_and_missing_users()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var inactive = User();
        inactive.IsActive = false;
        var deleted = User();
        deleted.DeletedAt = DateTime.UtcNow;
        database.Users.AddRange(inactive, deleted);
        await database.SaveChangesAsync();
        var missingId = long.MaxValue;
        var service = CreateUserService(
            scope.ServiceProvider,
            new RecordingMediaClient(),
            new RecordingUserSearch { Result = SearchTestResults.Page(inactive.Id, deleted.Id, missingId) });

        (await service.GetPublicAsync(
            new PublicUserLookup { Id = inactive.Id })).ShouldFail("Author not found");
        (await service.GetPublicAsync(
            new PublicUserLookup { Username = deleted.Username })).ShouldFail("Author not found");
        (await service.GetPublicAsync(
            new PublicUserLookup { Id = missingId })).ShouldFail("Author not found");
        (await service.GetPublicAsync(new PublicUserLookup())).ShouldFail("Author not found");
        Assert.Empty((await service.ListPublicAsync(PublicUserQuery())).ShouldSucceed().Users);
    }

    [Fact]
    public async Task following_list_filters_and_sorts_by_nested_follower_in_elasticsearch()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var follower = User();
        var first = User();
        var second = User();
        database.Users.AddRange(follower, first, second);
        await database.SaveChangesAsync();
        database.UserFollows.AddRange(
            Follow(follower.Id, first.Id, DateTime.UtcNow.AddMinutes(-1)),
            Follow(follower.Id, second.Id, DateTime.UtcNow));
        await database.SaveChangesAsync();
        var search = new RecordingUserSearch
        {
            Result = SearchTestResults.Page(second.Id, first.Id) with { Hits = null }
        };
        var service = CreateUserService(scope.ServiceProvider, new RecordingMediaClient(), search);

        var result = (await service.ListFollowingAsync(
            new FollowingQuery(), follower.Id)).ShouldSucceed();

        Assert.Equal([second.Id, first.Id], result.Users.Select(user => user.Id));
        Assert.Contains("followers.userId", search.Request.GetProperty("query").GetRawText());
        var sort = search.Request.GetProperty("sort")[0].GetProperty("followers.createdAt");
        Assert.Equal("followers", sort.GetProperty("nested").GetProperty("path").GetString());
        Assert.Contains(follower.Id.ToString(), sort.GetProperty("nested").GetProperty("filter").GetRawText());
        var failedResult = await service.ListFollowingAsync(new FollowingQuery(), 0);
        Assert.False(failedResult.IsSuccess);
        Assert.Equal(1, search.Calls);
    }

    [Fact]
    public async Task update_current_updates_only_own_profile_and_uploads_avatar_as_current_user()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var current = User();
        var other = User();
        database.Users.AddRange(current, other);
        await database.SaveChangesAsync();
        var originalOtherUsername = other.Username;
        var media = new RecordingMediaClient();
        var service = CreateUserService(scope.ServiceProvider, media, new RecordingUserSearch());
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var result = (await service.UpdateCurrentAsync(UpdateCurrentUser(
            $"new_{suffix}@x.com", $"new_{suffix}", "New Name", "New Bio", [1, 2], "avatar.png", "image/png"),
            current.Id)).ShouldSucceed();

        Assert.Equal($"new_{suffix}@x.com", result.Email);
        Assert.Equal($"new_{suffix}", result.Username);
        Assert.Equal("New Bio", result.Bio);
        Assert.Equal("/avatar-99.png", result.AvatarUrl);
        Assert.Equal(current.Id, media.UploaderId);
        Assert.True(result.IsActive);
        Assert.Equal(originalOtherUsername, (await database.Users.FindAsync(other.Id))!.Username);
        Assert.Equal(99, (await database.Users.FindAsync(current.Id))!.AvatarMediaId);
        var unauthorized = await service.UpdateCurrentAsync(
            UpdateCurrentUser(null, null, null, null, null, null, null), 0);
        Assert.False(unauthorized.IsSuccess);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task update_current_rejects_duplicate_email_or_username(bool email)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var current = User();
        var existing = User();
        database.Users.AddRange(current, existing);
        await database.SaveChangesAsync();
        var service = CreateUserService(scope.ServiceProvider, new RecordingMediaClient(), new RecordingUserSearch());
        var request = UpdateCurrentUser(
            email ? existing.Email : null,
            email ? null : existing.Username,
            null,
            null,
            null,
            null,
            null);

        var duplicateResult = await service.UpdateCurrentAsync(request, current.Id);
        duplicateResult.ShouldFail(email ? "Email already taken" : "Username already taken");
        (await service.UpdateCurrentAsync(request, long.MaxValue)).ShouldFail("User not found");
    }

    [Fact]
    public async Task settings_validate_all_values_before_one_batch_lookup_and_upsert()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var prefix = $"site.test_{Guid.NewGuid():N}";
        var nameKey = $"{prefix}.name";
        var enabledKey = $"{prefix}.enabled";
        var existing = new SettingEntity { Key = nameKey, Value = "Old", ValueType = "string" };
        database.Settings.Add(existing);
        await database.SaveChangesAsync();
        var repository = new CountingSettings(database);
        var service = CreateSettingService(scope.ServiceProvider, repository);

        var invalidResult = await service.UpdateAsync(SettingUpdate(new[]
        {
            Setting(nameKey, "Changed", "string", null, true),
            Setting($"{prefix}.bad", "bad", "boolean", null, false)
        }), 1);
        Assert.False(invalidResult.IsSuccess);
        Assert.Equal("Old", existing.Value);
        Assert.Equal(0, repository.BatchCalls);

        var result = (await service.UpdateAsync(SettingUpdate(new[]
        {
            Setting($" {nameKey.ToUpperInvariant()} ", "New", " STRING ", null, true),
            Setting(enabledKey, "true", "boolean", null, false)
        }), 1)).ShouldSucceed();

        Assert.Equal(1, repository.BatchCalls);
        Assert.Equal([nameKey, enabledKey], repository.Keys);
        Assert.Equal(2, result.Settings.Count);
        Assert.Equal("New", (await database.Settings.SingleAsync(setting => setting.Key == nameKey)).Value);
    }

    [Fact]
    public async Task settings_reject_invalid_batch_shapes_before_querying()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var repository = new CountingSettings(database);
        var service = CreateSettingService(scope.ServiceProvider, repository);
        var prefix = $"site.test_{Guid.NewGuid():N}";

        Assert.False((await service.UpdateAsync(new SettingUpdate(), 1)).IsSuccess);
        Assert.False((await service.UpdateAsync(SettingUpdate(
            Enumerable.Range(0, 101)
                .Select(index => Setting($"{prefix}.key_{index}", "value", "string", null, false))), 1)).IsSuccess);
        Assert.False((await service.UpdateAsync(SettingUpdate(new[]
        {
            Setting($" {prefix}.name ", "one", "string", null, false),
            Setting($"{prefix}.name", "two", "string", null, false)
        }), 1)).IsSuccess);

        Assert.Equal(0, repository.BatchCalls);
    }

    [Fact]
    public async Task settings_reject_invalid_keys_types_and_lengths_before_querying()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var repository = new CountingSettings(database);
        var service = CreateSettingService(scope.ServiceProvider, repository);
        var prefix = $"site.test_{Guid.NewGuid():N}";
        var invalidRequests = new[]
        {
            Setting("", "value", "string", null, false),
            Setting(new string('a', 151), "value", "string", null, false),
            Setting("site value", "value", "string", null, false),
            Setting($"{prefix}.type", "value", "xml", null, false),
            Setting($"{prefix}.value", new string('v', 20_001), "string", null, false),
            Setting($"{prefix}.description", "value", "string", new string('d', 2_001), false)
        };

        foreach (var request in invalidRequests)
            Assert.False((await service.UpdateAsync(SettingUpdate(new[] { request }), 1)).IsSuccess);

        Assert.Equal(0, repository.BatchCalls);
        var validJson = (await service.UpdateAsync(SettingUpdate(new[]
        {
            Setting($"{prefix}.json", "{}", "json", null, false)
        }), 1)).ShouldSucceed();
        Assert.Equal("json", Assert.Single(validJson.Settings).ValueType);
        Assert.Equal(1, repository.BatchCalls);
    }

    private static UserService CreateUserService(
        IServiceProvider services,
        RecordingMediaClient media,
        RecordingUserSearch search) => new(
            services.GetRequiredService<IAuthUnitOfWork>(),
            media,
            search,
            services.GetRequiredService<EmailConfirmationSender>());

    private static SettingService CreateSettingService(
        IServiceProvider services,
        ISettingRepository settings) => new(new AuthUnitOfWork(
            services.GetRequiredService<AuthDbContext>(),
            services.GetRequiredService<IUserRepository>(),
            services.GetRequiredService<IRoleRepository>(),
            services.GetRequiredService<IRefreshTokenRepository>(),
            services.GetRequiredService<IRolePermissionRepository>(),
            services.GetRequiredService<IModuleRepository>(),
            services.GetRequiredService<IModuleActionRepository>(),
            services.GetRequiredService<IUserFollowRepository>(),
            settings,
            services.GetRequiredService<ITwoFactorRepository>(),
            services.GetRequiredService<IExternalLoginRepository>(),
            services.GetRequiredService<IAuditLogRepository>(),
            services.GetRequiredService<IImportBatchReceiptRepository>()),
        services.GetRequiredService<IGoogleTokenVerifier>());

    private static UserEntity User(long? avatarId = null)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        return new UserEntity
        {
            Email = $"user_{suffix}@x.com",
            Username = $"user_{suffix}",
            DisplayName = $"User {suffix}",
            PasswordHash = "test",
            AvatarMediaId = avatarId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IsActive = true
        };
    }

    private static UserFollowEntity Follow(long followerId, long followingId, DateTime? createdAt = null) => new()
    {
        FollowerId = followerId,
        FollowingId = followingId,
        CreatedAt = createdAt ?? DateTime.UtcNow
    };

    private sealed class CountingSettings(AuthDbContext database) : SettingRepository(database), ISettingRepository
    {
        public int BatchCalls { get; private set; }
        public string[] Keys { get; private set; } = [];

        Task<List<SettingEntity>> ISettingRepository.GetByKeysAsync(
            IReadOnlyCollection<string> keys,
            CancellationToken cancellationToken)
        {
            BatchCalls++;
            Keys = keys.ToArray();
            return base.GetByKeysAsync(keys, cancellationToken);
        }

        Task<SettingEntity?> ISettingRepository.GetByKeyAsync(string key, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Settings must not issue per-key queries.");
    }
}
