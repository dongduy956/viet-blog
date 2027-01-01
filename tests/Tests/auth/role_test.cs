using Auth.Application.Interfaces;
using Auth.Infrastructure.Sinks;
using Contracts.Protos.Auth;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class role_test(host_auth host)
{
    private static string ShortUid() => Guid.NewGuid().ToString("N")[..8];
    private static string UniqueCode() => $"role_{ShortUid()}";
    private static string UniqueName(string prefix) => $"{prefix} {ShortUid()}";

    private static RoleCreation CreateRole(string code, string name, string? description) => new()
    {
        Code = code,
        Name = name,
        Description = description ?? string.Empty
    };

    private static RoleUpdate UpdateRole(
        long id,
        string? code,
        string? name,
        string? description,
        bool? isActive) => new()
        {
            Id = id,
            Code = code ?? string.Empty,
            Name = name ?? string.Empty,
            Description = description ?? string.Empty,
            IsActive = isActive ?? true
        };

    private static RoleParams SearchRole(
        string? before,
        string? after,
        int limit,
        string? search = null,
        bool? IsSystem = null,
        bool? IsActive = null,
        string? CreatedAtFrom = null)
    {
        var request = new RoleParams
        {
            Before = before ?? string.Empty,
            After = after ?? string.Empty,
            Limit = limit,
            Search = search ?? string.Empty
        };
        if (IsSystem.HasValue) request.IsSystem = IsSystem.Value;
        if (IsActive.HasValue) request.IsActive = IsActive.Value;
        if (!string.IsNullOrEmpty(CreatedAtFrom))
            request.CreatedAtFrom = Timestamp.FromDateTime(DateTime.Parse(CreatedAtFrom).ToUniversalTime());
        return request;
    }

    private static async Task IndexRolesAsync(IRoleSearchService searchService, params long[] roleIds)
    {
        var aggregate = await searchService.GetAggregateDataAsync(
            roleIds.Select(id => new RoleCdcEvent { Id = id }).ToArray());
        await searchService.IndexToElsAsync(aggregate);
        await searchService.RefreshAsync();
    }

    [Fact]
    public async Task create_role_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var code = UniqueCode();
        var name = UniqueName("Test Role");
        var result = (await service.CreateAsync(
            CreateRole(code, name, "A test role"))).ShouldSucceed().Role;

        Assert.NotNull(result);
        Assert.NotEqual(0L, result.Id);
        Assert.Equal(code, result.Code);
        Assert.Equal(name, result.Name);
        Assert.Equal("A test role", result.Description);
        Assert.True(result.IsActive);
        Assert.False(result.IsSystem);
    }

    [Fact]
    public async Task create_role_duplicate_code_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var code = UniqueCode();
        (await service.CreateAsync(CreateRole(code, "First", null))).ShouldSucceed();

        var result = await service.CreateAsync(CreateRole(code, "Second", null));
        result.ShouldFail("Role code already taken");
    }

    [Fact]
    public async Task create_role_duplicate_name_throws_a_domain_error()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();
        var name = UniqueName("Duplicate name");
        (await service.CreateAsync(CreateRole(UniqueCode(), name, null))).ShouldSucceed();

        var result = await service.CreateAsync(CreateRole(UniqueCode(), name, null));
        result.ShouldFail("Role name already taken");
    }

    [Fact]
    public async Task get_role_by_id_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var created = (await service.CreateAsync(
            CreateRole(UniqueCode(), "Get Test", null))).ShouldSucceed().Role;

        var result = (await service.GetByIdAsync(
            new RoleLookup { Id = created.Id })).ShouldSucceed().Role;

        Assert.NotNull(result);
        Assert.Equal(created.Id, result.Id);
        Assert.Equal(created.Code, result.Code);
        Assert.Equal(created.Name, result.Name);
    }

    [Fact]
    public async Task get_role_not_found()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var result = await service.GetByIdAsync(new RoleLookup { Id = 999999L });
        result.ShouldFail("Role not found");
    }

    [Fact]
    public async Task update_role_name_and_description_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var created = (await service.CreateAsync(
            CreateRole(UniqueCode(), "Original", "Original desc"))).ShouldSucceed().Role;

        var updated = (await service.UpdateAsync(
            UpdateRole(created.Id, null, "Updated Name", "Updated desc", null))).ShouldSucceed().Role;

        Assert.Equal("Updated Name", updated.Name);
        Assert.Equal("Updated desc", updated.Description);
        Assert.Equal(created.Code, updated.Code);
    }

    [Fact]
    public async Task update_role_code_duplicate_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var code1 = UniqueCode();
        var code2 = UniqueCode();

        (await service.CreateAsync(CreateRole(code1, UniqueName("Role 1"), null))).ShouldSucceed();
        var created2 = (await service.CreateAsync(
            CreateRole(code2, UniqueName("Role 2"), null))).ShouldSucceed().Role;

        var result = await service.UpdateAsync(UpdateRole(created2.Id, code1, null, null, null));
        result.ShouldFail("Role code already taken");
    }

    [Fact]
    public async Task update_role_toggle_active()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var created = (await service.CreateAsync(
            CreateRole(UniqueCode(), "Toggle Active", null))).ShouldSucceed().Role;
        Assert.True(created.IsActive);

        var updated = (await service.UpdateAsync(
            UpdateRole(created.Id, null, null, null, false))).ShouldSucceed().Role;
        Assert.False(updated.IsActive);
    }

    [Fact]
    public async Task delete_role_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var created = (await service.CreateAsync(
            CreateRole(UniqueCode(), "To Delete", null))).ShouldSucceed().Role;

        var deleted = (await service.DeleteAsync(
            new RoleLookup { Id = created.Id })).ShouldSucceed();
        Assert.True(deleted.Success);

        // Should not be found after soft-delete
        var result = await service.GetByIdAsync(new RoleLookup { Id = created.Id });
        result.ShouldFail("Role not found");
    }

    [Fact]
    public async Task delete_not_found_returns_false()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var result = await service.DeleteAsync(new RoleLookup { Id = 999999L });
        result.ShouldFail("Role not found");
    }

    [Fact]
    public async Task delete_many_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var r1 = (await service.CreateAsync(CreateRole(UniqueCode(), "DM1", null))).ShouldSucceed().Role;
        var r2 = (await service.CreateAsync(CreateRole(UniqueCode(), "DM2", null))).ShouldSucceed().Role;
        var r3 = (await service.CreateAsync(CreateRole(UniqueCode(), "DM3", null))).ShouldSucceed().Role;

        var ids = new List<long> { r1.Id, r2.Id, r3.Id };
        var deleteRequest = new BatchDeletion();
        deleteRequest.Ids.AddRange(ids);
        var deletedCount = (await service.DeleteManyAsync(deleteRequest)).ShouldSucceed().DeletedCount;

        Assert.Equal(3, deletedCount);

        foreach (var id in ids)
        {
            var result = await service.GetByIdAsync(new RoleLookup { Id = id });
            result.ShouldFail("Role not found");
        }
    }

    [Fact]
    public async Task delete_many_not_found_returns_zero()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();

        var request = new BatchDeletion();
        request.Ids.AddRange([999991L, 999992L]);
        var count = (await service.DeleteManyAsync(request)).ShouldSucceed().DeletedCount;
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task list_roles_paginates_forward()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();
        var searchService = scope.ServiceProvider.GetRequiredService<IRoleSearchService>();

        var r1 = (await service.CreateAsync(CreateRole(UniqueCode(), "LF1", null))).ShouldSucceed().Role;
        var r2 = (await service.CreateAsync(CreateRole(UniqueCode(), "LF2", null))).ShouldSucceed().Role;
        var r3 = (await service.CreateAsync(CreateRole(UniqueCode(), "LF3", null))).ShouldSucceed().Role;
        await IndexRolesAsync(searchService, r1.Id, r2.Id, r3.Id);

        var page1 = (await service.ListAsync(SearchRole(null, null, 2))).ShouldSucceed();
        Assert.NotNull(page1);
        Assert.Equal(2, page1.Roles.Count);
        Assert.Equal(r3.Id, page1.Roles[0].Id);
        Assert.Equal(r2.Id, page1.Roles[1].Id);
        Assert.NotNull(page1.After);
        Assert.Empty(page1.Before);

        var page2 = (await service.ListAsync(SearchRole(null, page1.After, 2))).ShouldSucceed();
        Assert.NotNull(page2);
        Assert.NotEmpty(page2.Roles);
        Assert.Equal(r1.Id, page2.Roles[0].Id);
    }

    [Fact]
    public async Task list_roles_returns_ordered_by_created_at_desc()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();
        var searchService = scope.ServiceProvider.GetRequiredService<IRoleSearchService>();

        var r1 = (await service.CreateAsync(CreateRole(UniqueCode(), "OR1", null))).ShouldSucceed().Role;
        var r2 = (await service.CreateAsync(CreateRole(UniqueCode(), "OR2", null))).ShouldSucceed().Role;
        await IndexRolesAsync(searchService, r1.Id, r2.Id);

        var result = (await service.ListAsync(SearchRole(null, null, 10))).ShouldSucceed();
        Assert.NotEmpty(result.Roles);

        var ids = result.Roles.Select(r => r.Id).ToList();
        var idx1 = ids.IndexOf(r1.Id);
        var idx2 = ids.IndexOf(r2.Id);
        Assert.True(idx2 >= 0 && idx1 >= 0);
        Assert.True(idx2 < idx1, "r2 (created later) should appear before r1");
    }

    [Fact]
    public async Task list_roles_filters_by_search_and_status()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();
        var searchService = scope.ServiceProvider.GetRequiredService<IRoleSearchService>();

        var search = $"Filter {ShortUid()}";
        var older = (await service.CreateAsync(
            CreateRole(UniqueCode(), $"{search} Older", null))).ShouldSucceed().Role;
        await Task.Delay(10);
        var newer = (await service.CreateAsync(
            CreateRole(UniqueCode(), $"{search} Newer", null))).ShouldSucceed().Role;
        (await service.UpdateAsync(UpdateRole(older.Id, null, null, null, false))).ShouldSucceed();
        (await service.UpdateAsync(UpdateRole(newer.Id, null, null, null, false))).ShouldSucceed();
        await IndexRolesAsync(searchService, older.Id, newer.Id);

        var result = (await service.ListAsync(SearchRole(
            null,
            null,
            10,
            search,
            IsSystem: false,
            IsActive: false,
            CreatedAtFrom: newer.CreatedAt))).ShouldSucceed();

        var role = Assert.Single(result.Roles);
        Assert.Equal(newer.Id, role.Id);
    }

    [Fact]
    public async Task create_with_the_code_of_a_deleted_role_is_a_conflict()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRoleService>();
        var code = UniqueCode();
        var created = (await service.CreateAsync(CreateRole(code, UniqueName("Deleted"), null))).ShouldSucceed();
        (await service.DeleteAsync(new RoleLookup { Id = created.Role.Id })).ShouldSucceed();

        var result = await service.CreateAsync(CreateRole(code, UniqueName("Again"), null));

        result.ShouldFail("Role code already taken");
    }
}
