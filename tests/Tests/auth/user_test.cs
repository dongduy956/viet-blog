using Auth.Application.Interfaces;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Persistence;
using Auth.Infrastructure.Sinks;
using Contracts.Protos.Auth;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class user_test(host_auth host)
{
    private static string ShortUid() => Guid.NewGuid().ToString("N")[..8];
    private static string UniqueEmail() => $"t_{ShortUid()}@x.com";
    private static string UniqueUsername() => $"u_{ShortUid()}";
    private const string Password = "Password123!";

    private static UserCreation CreateUser(
        string email,
        string username,
        string displayName,
        string password,
        string? bio,
        byte[]? avatarFileContent,
        string? avatarFileName,
        string? avatarMimeType) => new()
        {
            Email = email,
            Username = username,
            DisplayName = displayName,
            Password = password,
            Bio = bio ?? string.Empty,
            AvatarFileContent = avatarFileContent == null ? ByteString.Empty : ByteString.CopyFrom(avatarFileContent),
            AvatarFileName = avatarFileName ?? string.Empty,
            AvatarMimeType = avatarMimeType ?? string.Empty,
            ActorId = 1
        };

    private static UserUpdate UpdateUser(
        long id,
        string? email,
        string? username,
        string? displayName,
        string? bio,
        byte[]? avatarFileContent,
        string? avatarFileName,
        string? avatarMimeType,
        bool? isActive) => new()
        {
            Id = id,
            Email = email ?? string.Empty,
            Username = username ?? string.Empty,
            DisplayName = displayName ?? string.Empty,
            Bio = bio ?? string.Empty,
            AvatarFileContent = avatarFileContent == null ? ByteString.Empty : ByteString.CopyFrom(avatarFileContent),
            AvatarFileName = avatarFileName ?? string.Empty,
            AvatarMimeType = avatarMimeType ?? string.Empty,
            IsActive = isActive ?? true,
            ActorId = 1
        };

    private static UserParams SearchUser(
        string? before,
        string? after,
        int limit = 20,
        string? search = null,
        bool? IsActive = null,
        List<long>? RoleIds = null,
        DateTime? CreatedAtFrom = null,
        DateTime? CreatedAtTo = null)
    {
        var request = new UserParams
        {
            Before = before ?? string.Empty,
            After = after ?? string.Empty,
            Limit = limit,
            Search = search ?? string.Empty
        };
        if (IsActive.HasValue) request.IsActive = IsActive.Value;
        if (RoleIds != null) request.RoleIds.AddRange(RoleIds);
        if (CreatedAtFrom.HasValue) request.CreatedAtFrom = Timestamp.FromDateTime(CreatedAtFrom.Value.ToUniversalTime());
        if (CreatedAtTo.HasValue) request.CreatedAtTo = Timestamp.FromDateTime(CreatedAtTo.Value.ToUniversalTime());
        return request;
    }

    private static BatchDeletion DeleteManyRequest(IEnumerable<long> ids)
    {
        var request = new BatchDeletion();
        request.Ids.AddRange(ids);
        return request;
    }

    private static UserRoleUpsert UpsertRolesRequest(long userId, IEnumerable<long> roleIds)
    {
        var request = new UserRoleUpsert { UserId = userId };
        request.RoleIds.AddRange(roleIds);
        return request;
    }

    private static async Task<List<long>> GetAssignedRoleIdsAsync(IServiceScope scope, long userId) =>
        await scope.ServiceProvider.GetRequiredService<AuthDbContext>().UserRoles
            .Where(userRole => userRole.UserId == userId)
            .OrderBy(userRole => userRole.RoleId)
            .Select(userRole => userRole.RoleId)
            .ToListAsync();

    [Fact]
    public async Task create_user_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        var result = (await service.CreateAsync(
            CreateUser(email, username, "Test UserEntity", Password, null, null, null, null))).ShouldSucceed();

        Assert.NotNull(result);
        Assert.NotEqual(0L, result.Id);
        Assert.Equal(email, result.Email);
        Assert.Equal(username, result.Username);
        Assert.Equal("Test UserEntity", result.DisplayName);

        var saved = await uow.Users.GetByIdAsync(result.Id);
        Assert.NotNull(saved);
        Assert.Equal(email, saved.Email);
        Assert.True(saved.IsActive);
    }

    [Fact]
    public async Task create_user_duplicate_email_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var email = UniqueEmail();
        (await service.CreateAsync(
            CreateUser(email, UniqueUsername(), "First", Password, null, null, null, null))).ShouldSucceed();

        var result = await service.CreateAsync(
            CreateUser(email, UniqueUsername(), "Second", Password, null, null, null, null));
        result.ShouldFail("Email already taken");
    }

    [Fact]
    public async Task get_user_by_id_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        var created = (await service.CreateAsync(
            CreateUser(email, username, "Get Test", Password, null, null, null, null))).ShouldSucceed();

        var result = (await service.GetByIdAsync(
            new UserLookup { Id = created.Id })).ShouldSucceed();

        Assert.NotNull(result);
        Assert.Equal(created.Id, result.Id);
        Assert.Equal(email, result.Email);
        Assert.Equal(username, result.Username);
    }

    [Fact]
    public async Task get_user_not_found()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var result = await service.GetByIdAsync(new UserLookup { Id = 999999L });
        result.ShouldFail("User not found");
    }

    [Fact]
    public async Task update_user_display_name_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var email = UniqueEmail();
        var created = (await service.CreateAsync(
            CreateUser(email, UniqueUsername(), "Original", Password, null, null, null, null))).ShouldSucceed();

        var updated = (await service.UpdateAsync(
            UpdateUser(created.Id, null, null, "Updated Name", null, null, null, null, null))).ShouldSucceed();

        Assert.Equal("Updated Name", updated.DisplayName);
        Assert.Equal(email, updated.Email);
    }

    [Fact]
    public async Task delete_user_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();

        var created = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "To Delete", Password, null, null, null, null))).ShouldSucceed();

        var deleted = (await service.DeleteAsync(
            new UserLookup { Id = created.Id }, actorId: 0)).ShouldSucceed();
        Assert.True(deleted.Success);

        var saved = await uow.Users.GetByIdAsync(created.Id);
        Assert.NotNull(saved);
        Assert.NotNull(saved.DeletedAt); // soft-delete
    }

    [Fact]
    public async Task delete_not_found_returns_false()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var result = await service.DeleteAsync(new UserLookup { Id = 999999L }, actorId: 0);
        result.ShouldFail("User not found");
    }

    [Fact]
    public async Task delete_current_user_is_rejected()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();

        var created = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "Current UserEntity", Password, null, null, null, null))).ShouldSucceed();

        var result = await service.DeleteAsync(
            new UserLookup { Id = created.Id }, actorId: created.Id);
        result.ShouldFail("Cannot delete the currently logged-in account");
        var saved = await uow.Users.GetByIdAsync(created.Id);
        Assert.NotNull(saved);
        Assert.Null(saved.DeletedAt);
    }

    [Fact]
    public async Task delete_many_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();

        var u1 = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "DM1", Password, null, null, null, null))).ShouldSucceed();
        var u2 = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "DM2", Password, null, null, null, null))).ShouldSucceed();
        var u3 = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "DM3", Password, null, null, null, null))).ShouldSucceed();

        var ids = new List<long> { u1.Id, u2.Id, u3.Id };
        var deleted = (await service.DeleteManyAsync(DeleteManyRequest(ids), actorId: 0)).ShouldSucceed();

        Assert.Equal(3, deleted.DeletedCount);

        foreach (var id in ids)
        {
            var saved = await uow.Users.GetByIdAsync(id);
            Assert.NotNull(saved);
            Assert.NotNull(saved.DeletedAt);
        }
    }

    [Fact]
    public async Task delete_many_not_found_returns_zero()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var result = (await service.DeleteManyAsync(
            DeleteManyRequest([999991L, 999992L]), actorId: 0)).ShouldSucceed();
        Assert.Equal(0, result.DeletedCount);
    }

    [Fact]
    public async Task delete_many_rejects_batch_containing_current_user()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();

        var currentUser = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "Current Batch UserEntity", Password, null, null, null, null))).ShouldSucceed();
        var otherUser = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "Other Batch UserEntity", Password, null, null, null, null))).ShouldSucceed();

        var result = await service.DeleteManyAsync(
            DeleteManyRequest([currentUser.Id, otherUser.Id]), actorId: currentUser.Id);
        result.ShouldFail("Cannot delete the currently logged-in account");

        var savedCurrentUser = await uow.Users.GetByIdAsync(currentUser.Id);
        var savedOtherUser = await uow.Users.GetByIdAsync(otherUser.Id);
        Assert.NotNull(savedCurrentUser);
        Assert.NotNull(savedOtherUser);
        Assert.Null(savedCurrentUser.DeletedAt);
        Assert.Null(savedOtherUser.DeletedAt);
    }

    // ===================== ListAsync (cursor pagination) =====================

    [Fact]
    public async Task list_users_after_paginates_forward()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        // Create 3 users
        var u1 = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "AF1", Password, null, null, null, null))).ShouldSucceed();
        var u2 = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "AF2", Password, null, null, null, null))).ShouldSucceed();
        var u3 = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "AF3", Password, null, null, null, null))).ShouldSucceed();
        await IndexUsersAsync(scope);

        // First page: limit 2 returns u3, u2; has After cursor
        var page1 = (await service.ListAsync(SearchUser(null, null, 2))).ShouldSucceed();
        Assert.NotNull(page1);
        Assert.Equal(2, page1.Users.Count);
        Assert.Equal(u3.Id, page1.Users[0].Id);
        Assert.Equal(u2.Id, page1.Users[1].Id);
        Assert.NotNull(page1.After);
        Assert.Empty(page1.Before);

        // Second page using After: returns u1 + earlier users
        var page2 = (await service.ListAsync(SearchUser(null, page1.After, 2))).ShouldSucceed();
        Assert.NotNull(page2);
        Assert.NotEmpty(page2.Users);
        Assert.Equal(u1.Id, page2.Users[0].Id);
    }

    [Fact]
    public async Task list_users_before_paginates_backward()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "BF1", Password, null, null, null, null))).ShouldSucceed();
        (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "BF2", Password, null, null, null, null))).ShouldSucceed();
        (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "BF3", Password, null, null, null, null))).ShouldSucceed();
        await IndexUsersAsync(scope);

        // Go forward first to get a cursor
        var page1 = (await service.ListAsync(SearchUser(null, null, 2))).ShouldSucceed();
        Assert.NotNull(page1.After);

        // Go backward using Before cursor from page1
        var pageBack = (await service.ListAsync(SearchUser(page1.Before, null, 2))).ShouldSucceed();
        Assert.NotNull(pageBack);
        // When going before, the last item of current page is the cursor source for After
    }

    [Fact]
    public async Task list_users_returns_ordered_by_created_at_desc()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var u1 = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "OR1", Password, null, null, null, null))).ShouldSucceed();
        var u2 = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "OR2", Password, null, null, null, null))).ShouldSucceed();
        await IndexUsersAsync(scope);

        var result = (await service.ListAsync(SearchUser(null, null, 10))).ShouldSucceed();
        Assert.NotNull(result);
        Assert.NotEmpty(result.Users);

        // Our users should appear in reverse creation order
        var ids = result.Users.Select(u => u.Id).ToList();
        var idx1 = ids.IndexOf(u1.Id);
        var idx2 = ids.IndexOf(u2.Id);
        Assert.True(idx2 >= 0 && idx1 >= 0);
        Assert.True(idx2 < idx1, "u2 (created later) should appear before u1");
    }

    [Fact]
    public async Task list_users_filters_by_search_status_role_and_created_at()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();
        var search = $"UserEntity Filter {ShortUid()}";
        var roleId = await CreateRoleAsync(scope, $"filter_role_{ShortUid()}", "Filter Role");

        var older = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), $"{search} Older", Password, null, null, null, null))).ShouldSucceed();
        await Task.Delay(10);
        var newer = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), $"{search} Newer", Password, null, null, null, null))).ShouldSucceed();
        (await service.UpdateAsync(
            UpdateUser(older.Id, null, null, null, null, null, null, null, false))).ShouldSucceed();
        (await service.UpdateAsync(
            UpdateUser(newer.Id, null, null, null, null, null, null, null, false))).ShouldSucceed();
        (await service.UpsertRolesAsync(UpsertRolesRequest(newer.Id, [roleId]))).ShouldSucceed();
        var newerCreatedAt = await scope.ServiceProvider.GetRequiredService<AuthDbContext>().Users
            .Where(user => user.Id == newer.Id)
            .Select(user => user.CreatedAt)
            .SingleAsync();
        await IndexUsersAsync(scope);

        var result = (await service.ListAsync(SearchUser(
            null,
            null,
            10,
            search,
            IsActive: false,
            RoleIds: [roleId],
            CreatedAtFrom: newerCreatedAt))).ShouldSucceed();

        var user = Assert.Single(result.Users);
        Assert.Equal(newer.Id, user.Id);
    }

    // ===================== Roles =====================

    private static async Task IndexUsersAsync(IServiceScope scope)
    {
        var searchService = scope.ServiceProvider.GetRequiredService<IUserSearchService>();
        var data = await searchService.GetAggregateDataAsync(null, int.MaxValue);
        await searchService.IndexToElsAsync(data);
        await searchService.RefreshAsync();
    }

    private async Task<long> CreateRoleAsync(IServiceScope scope, string code, string name)
    {
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var role = new Auth.Domain.Entities.RoleEntity
        {
            Code = code,
            Name = name,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        return role.Id;
    }

    [Fact]
    public async Task get_user_by_id_with_roles_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var created = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "Role Test", Password, null, null, null, null))).ShouldSucceed();

        var result = (await service.GetByIdAsync(
            new UserLookup { Id = created.Id })).ShouldSucceed();
        Assert.Equal(created.Id, result.Id);
        Assert.Empty(await GetAssignedRoleIdsAsync(scope, created.Id));

        // Create roles and assign
        var roleId1 = await CreateRoleAsync(scope, "get_role_admin", "Administrator");
        var roleId2 = await CreateRoleAsync(scope, "get_role_editor", "Editor");

        var updated = (await service.UpsertRolesAsync(
            UpsertRolesRequest(created.Id, [roleId1, roleId2]))).ShouldSucceed();
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal([roleId1, roleId2], await GetAssignedRoleIdsAsync(scope, created.Id));
    }

    // Saving roles replaces all of them, so a caller has to know about the ones that are switched off.
    [Fact]
    public async Task get_user_by_id_lists_switched_off_roles_separately()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();
        var created = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "Inactive Role", Password, null, null, null, null))).ShouldSucceed();
        var on = await CreateRoleAsync(scope, "get_role_on", "On");
        var off = await CreateRoleAsync(scope, "get_role_off", "Off");
        (await service.UpsertRolesAsync(UpsertRolesRequest(created.Id, [on, off]))).ShouldSucceed();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
        (await uow.Roles.Query().SingleAsync(role => role.Id == off)).IsActive = false;
        await uow.SaveChangesAsync();

        var result = (await service.GetByIdAsync(new UserLookup { Id = created.Id })).ShouldSucceed();

        Assert.Equal(on, Assert.Single(result.Roles).Id);
        Assert.Equal(off, Assert.Single(result.InactiveRoles).Id);
    }

    [Fact]
    public async Task upsert_roles_adds_new_roles()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var created = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "Upsert Add", Password, null, null, null, null))).ShouldSucceed();

        var roleId1 = await CreateRoleAsync(scope, "add_role_1", "Role 1");
        var roleId2 = await CreateRoleAsync(scope, "add_role_2", "Role 2");

        // Add role1
        (await service.UpsertRolesAsync(
            UpsertRolesRequest(created.Id, [roleId1]))).ShouldSucceed();
        Assert.Equal([roleId1], await GetAssignedRoleIdsAsync(scope, created.Id));

        // Add role2 alongside role1
        (await service.UpsertRolesAsync(
            UpsertRolesRequest(created.Id, [roleId1, roleId2]))).ShouldSucceed();
        Assert.Equal([roleId1, roleId2], await GetAssignedRoleIdsAsync(scope, created.Id));
    }

    [Fact]
    public async Task upsert_roles_removes_roles()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var created = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "Upsert Remove", Password, null, null, null, null))).ShouldSucceed();

        var roleId1 = await CreateRoleAsync(scope, "rem_role_1", "Remove 1");
        var roleId2 = await CreateRoleAsync(scope, "rem_role_2", "Remove 2");

        // Assign both
        (await service.UpsertRolesAsync(
            UpsertRolesRequest(created.Id, [roleId1, roleId2]))).ShouldSucceed();
        Assert.Equal([roleId1, roleId2], await GetAssignedRoleIdsAsync(scope, created.Id));

        // Remove role2
        (await service.UpsertRolesAsync(
            UpsertRolesRequest(created.Id, [roleId1]))).ShouldSucceed();
        Assert.Equal([roleId1], await GetAssignedRoleIdsAsync(scope, created.Id));
    }

    [Fact]
    public async Task upsert_roles_replaces_all_roles()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var created = (await service.CreateAsync(
            CreateUser(UniqueEmail(), UniqueUsername(), "Upsert Replace", Password, null, null, null, null))).ShouldSucceed();

        var roleId1 = await CreateRoleAsync(scope, "rep_role_1", "Replace 1");
        var roleId2 = await CreateRoleAsync(scope, "rep_role_2", "Replace 2");
        var roleId3 = await CreateRoleAsync(scope, "rep_role_3", "Replace 3");

        // Assign role1, role2
        (await service.UpsertRolesAsync(
            UpsertRolesRequest(created.Id, [roleId1, roleId2]))).ShouldSucceed();
        Assert.Equal([roleId1, roleId2], await GetAssignedRoleIdsAsync(scope, created.Id));

        // Replace with role2, role3
        (await service.UpsertRolesAsync(
            UpsertRolesRequest(created.Id, [roleId2, roleId3]))).ShouldSucceed();
        Assert.Equal([roleId2, roleId3], await GetAssignedRoleIdsAsync(scope, created.Id));
    }

    [Fact]
    public async Task upsert_roles_user_not_found_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        var result = await service.UpsertRolesAsync(UpsertRolesRequest(999999L, []));
        result.ShouldFail("User not found");
    }
}

