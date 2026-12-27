using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Infrastructure.Persistence;
using Contracts.Protos.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class permission_test(host_auth host)
{
    private static string ShortUid() => Guid.NewGuid().ToString("N")[..8];

    private static async Task<Auth.Domain.Entities.ActionEntity> GetOrCreateActionAsync(
        AuthDbContext db,
        string code,
        string name,
        long bitValue,
        int sortOrder)
    {
        var action = await db.Actions.SingleOrDefaultAsync(item => item.Code == code);
        if (action is not null) return action;

        action = new Auth.Domain.Entities.ActionEntity
        {
            Code = code,
            Name = name,
            BitValue = bitValue,
            IsActive = true,
            SortOrder = sortOrder,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Actions.Add(action);
        await db.SaveChangesAsync();
        return action;
    }

    // ===================== GetModulePermissionsAsync =====================

    // ===================== GetModulePermissionsAsync (by role) =====================

    [Fact]
    public async Task get_module_permissions_no_permissions_returns_zero()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

        // Seed a module + action
        var moduleCode = $"mod_{ShortUid()}";
        var module = new ModuleEntity
        {
            Code = moduleCode,
            Name = "Test Module",
            IsActive = true,
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Modules.Add(module);
        await db.SaveChangesAsync();

        var actionCode = $"act_{ShortUid()}";
        var action = new Auth.Domain.Entities.ActionEntity
        {
            Code = actionCode,
            Name = "Test Action",
            BitValue = 101,
            IsActive = true,
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Actions.Add(action);
        await db.SaveChangesAsync();

        db.ModuleActions.Add(new ModuleActionEntity { ModuleId = module.Id, ActionId = action.Id });
        await db.SaveChangesAsync();

        // Create a role without any permission for this module
        var role = new RoleEntity
        {
            Code = $"role_{ShortUid()}",
            Name = $"Test Role {ShortUid()}",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        // Act
        var result = (await service.GetModulePermissionsAsync(
            new ModuleParams { RoleId = role.Id })).ShouldSucceed();

        // Assert: role exists, module shows with permission_mark = 0
        Assert.NotNull(result);
        var moduleDto = Assert.Single(result.Modules, m => m.ModuleId == module.Id);
        Assert.Equal(module.Name, moduleDto.ModuleName);
        Assert.Single(moduleDto.Actions);
        Assert.Equal(0, moduleDto.Actions.First(x => x.ActionCode == actionCode).PermissionMask);
    }

    [Fact]
    public async Task get_module_permissions_role_full_permissions()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

        // Seed module
        var moduleCode = $"mod_{ShortUid()}";
        var module = new ModuleEntity
        {
            Code = moduleCode,
            Name = "Post Management",
            IsActive = true,
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Modules.Add(module);
        await db.SaveChangesAsync();

        // Seed actions
        var actionRead = await GetOrCreateActionAsync(db, "read", "Read", 1, 1);
        var actionCreate = await GetOrCreateActionAsync(db, "create", "Create", 2, 2);

        // Seed module_actions
        db.ModuleActions.AddRange(
            new ModuleActionEntity { ModuleId = module.Id, ActionId = actionRead.Id },
            new ModuleActionEntity { ModuleId = module.Id, ActionId = actionCreate.Id });
        await db.SaveChangesAsync();

        // Create role with full permission mask (read=1, create=2 => mask=3)
        var role = new RoleEntity
        {
            Code = $"role_{ShortUid()}",
            Name = "Admin Role",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        // Create role_permission with full mask
        db.RolePermissions.Add(new RolePermissionEntity
        {
            RoleId = role.Id,
            ModuleId = module.Id,
            PermissionMask = 3
        });
        await db.SaveChangesAsync();

        // Act - call by roleId
        var result = (await service.GetModulePermissionsAsync(
            new ModuleParams { RoleId = role.Id })).ShouldSucceed();

        // Assert
        Assert.NotNull(result);
        var moduleDto = Assert.Single(result.Modules, m => m.ModuleId == module.Id);
        Assert.Equal(module.Id, moduleDto.ModuleId);
        Assert.Equal(module.Name, moduleDto.ModuleName);
        Assert.Equal(2, moduleDto.Actions.Count);
        Assert.Contains(moduleDto.Actions, a => a.ActionCode == "read");
        Assert.Contains(moduleDto.Actions, a => a.ActionCode == "create");
        // Full permission: permission_mark = mask & bit_value
        Assert.Equal(1, moduleDto.Actions.First(a => a.ActionCode == "read").PermissionMask);
        Assert.Equal(2, moduleDto.Actions.First(a => a.ActionCode == "create").PermissionMask);
    }

    [Fact]
    public async Task get_module_permissions_grant_all_role_returns_every_available_action()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

        var suffix = ShortUid();
        var readCode = $"read_all_{suffix}";
        var writeCode = $"write_all_{suffix}";
        var readBit = 1L << 42;
        var writeBit = 1L << 43;
        var module = new ModuleEntity
        {
            Code = $"grant_all_{suffix}",
            Name = "Grant All Module",
            IsActive = true,
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var readAction = new Auth.Domain.Entities.ActionEntity
        {
            Code = readCode,
            Name = "Read",
            BitValue = readBit,
            IsActive = true,
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var writeAction = new Auth.Domain.Entities.ActionEntity
        {
            Code = writeCode,
            Name = "Write",
            BitValue = writeBit,
            IsActive = true,
            SortOrder = 2,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Modules.Add(module);
        db.Actions.AddRange(readAction, writeAction);
        await db.SaveChangesAsync();
        db.ModuleActions.AddRange(
            new ModuleActionEntity { ModuleId = module.Id, ActionId = readAction.Id },
            new ModuleActionEntity { ModuleId = module.Id, ActionId = writeAction.Id });

        var role = new RoleEntity
        {
            Code = $"grant_all_role_{suffix}",
            Name = "Grant All Role",
            IsActive = true,
            GrantAllPermissions = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var result = (await service.GetModulePermissionsAsync(
            new ModuleParams { RoleId = role.Id })).ShouldSucceed();

        var moduleDto = Assert.Single(result.Modules, m => m.ModuleId == module.Id);
        Assert.Equal(readBit, moduleDto.Actions.Single(a => a.ActionCode == readCode).PermissionMask);
        Assert.Equal(writeBit, moduleDto.Actions.Single(a => a.ActionCode == writeCode).PermissionMask);
    }

    [Fact]
    public async Task get_user_permissions_combines_overlapping_role_masks_with_bitwise_or()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

        var suffix = ShortUid();
        var readCode = $"read_{suffix}";
        var writeCode = $"write_{suffix}";
        var readBit = 1L << 40;
        var writeBit = 1L << 41;

        var module = new ModuleEntity
        {
            Code = $"mod_{suffix}",
            Name = "Effective Permissions Module",
            IsActive = true,
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var readAction = new Auth.Domain.Entities.ActionEntity
        {
            Code = readCode,
            Name = "Read",
            BitValue = readBit,
            IsActive = true,
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var writeAction = new Auth.Domain.Entities.ActionEntity
        {
            Code = writeCode,
            Name = "Write",
            BitValue = writeBit,
            IsActive = true,
            SortOrder = 2,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Modules.Add(module);
        db.Actions.AddRange(readAction, writeAction);
        await db.SaveChangesAsync();

        db.ModuleActions.AddRange(
            new ModuleActionEntity { ModuleId = module.Id, ActionId = readAction.Id },
            new ModuleActionEntity { ModuleId = module.Id, ActionId = writeAction.Id });

        var roleA = new RoleEntity
        {
            Code = $"role_a_{suffix}",
            Name = "Role A",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var roleB = new RoleEntity
        {
            Code = $"role_b_{suffix}",
            Name = "Role B",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Roles.AddRange(roleA, roleB);
        await db.SaveChangesAsync();

        db.RolePermissions.AddRange(
            new RolePermissionEntity { RoleId = roleA.Id, ModuleId = module.Id, PermissionMask = readBit },
            new RolePermissionEntity { RoleId = roleB.Id, ModuleId = module.Id, PermissionMask = readBit });

        var user = new UserEntity
        {
            Email = $"{suffix}@permissions.test",
            Username = $"permissions_{suffix}",
            DisplayName = "Permissions UserEntity",
            PasswordHash = "test",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.UserRoles.AddRange(
            new UserRoleEntity { UserId = user.Id, RoleId = roleA.Id, CreatedAt = DateTime.UtcNow },
            new UserRoleEntity { UserId = user.Id, RoleId = roleB.Id, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var result = (await service.GetUserPermissionsAsync(
            new UserIdentity { UserId = user.Id })).ShouldSucceed();

        var moduleDto = Assert.Single(result.Modules, m => m.ModuleId == module.Id);
        Assert.Equal(module.Code, moduleDto.ModuleCode);
        Assert.Equal(module.Description ?? string.Empty, moduleDto.ModuleDescription);
        Assert.Equal(readBit, moduleDto.Actions.Single(a => a.ActionCode == readCode).PermissionMask);
        Assert.Equal(0, moduleDto.Actions.Single(a => a.ActionCode == writeCode).PermissionMask);
        Assert.Equal([roleA.Id, roleB.Id], moduleDto.GrantingRoleIds.OrderBy(id => id));
        var readPermission = moduleDto.Actions.Single(a => a.ActionCode == readCode);
        Assert.Equal(readAction.Name, readPermission.ActionName);
        Assert.Equal(readAction.Description ?? string.Empty, readPermission.ActionDescription);
        Assert.Equal(readBit, readPermission.ActionBitValue);
    }

    // ===================== UpsertRolePermissionsAsync =====================

    [Fact]
    public async Task upsert_role_permissions_grant_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

        // Seed module + actions
        var module = new ModuleEntity
        {
            Code = $"mod_{ShortUid()}",
            Name = "Test Module",
            IsActive = true,
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Modules.Add(module);
        await db.SaveChangesAsync();

        var actionUpdate = await GetOrCreateActionAsync(db, "update", "Update", 4, 3);
        var actionDelete = await GetOrCreateActionAsync(db, "delete", "Delete", 8, 4);

        db.ModuleActions.AddRange(
            new ModuleActionEntity { ModuleId = module.Id, ActionId = actionUpdate.Id },
            new ModuleActionEntity { ModuleId = module.Id, ActionId = actionDelete.Id });
        await db.SaveChangesAsync();

        // Create a role
        var role = new RoleEntity
        {
            Code = $"role_{ShortUid()}",
            Name = $"Test Role {ShortUid()}",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        // Act: grant update + delete
        var request = new RolePermissionUpsert
        {
            RoleId = role.Id,
            Modules =
            {
                new ModulePermissionInputMessage
                {
                    ModuleId = module.Id,
                    Actions =
                    {
                        new ActionPermissionInputMessage { ActionCode = "update", IsGranted = true },
                        new ActionPermissionInputMessage { ActionCode = "delete", IsGranted = true }
                    }
                }
            }
        };
        var result = await service.UpsertRolePermissionsAsync(request);

        // Assert
        Assert.True(result.ShouldSucceed().Success);


        // Verify via GetModulePermissionsAsync
        var permissions = (await service.GetModulePermissionsAsync(
            new ModuleParams { RoleId = role.Id })).ShouldSucceed();
        var moduleDto = Assert.Single(permissions.Modules, m => m.ModuleId == module.Id);
        Assert.Equal(2, moduleDto.Actions.Count);
        Assert.Equal(4, moduleDto.Actions.First(a => a.ActionCode == "update").PermissionMask);
        Assert.Equal(8, moduleDto.Actions.First(a => a.ActionCode == "delete").PermissionMask);
    }

    [Fact]
    public async Task upsert_role_permissions_revoke_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

        // Seed module + actions
        var module = new ModuleEntity
        {
            Code = $"mod_{ShortUid()}",
            Name = "Test Module",
            IsActive = true,
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Modules.Add(module);
        await db.SaveChangesAsync();

        var actionRead = await GetOrCreateActionAsync(db, "read", "Read", 1, 1);
        var actionCreate = await GetOrCreateActionAsync(db, "create", "Create", 2, 2);

        db.ModuleActions.AddRange(
            new ModuleActionEntity { ModuleId = module.Id, ActionId = actionRead.Id },
            new ModuleActionEntity { ModuleId = module.Id, ActionId = actionCreate.Id });
        await db.SaveChangesAsync();

        // Create a role with full permissions (read=1, create=2 => mask=3)
        var role = new RoleEntity
        {
            Code = $"role_{ShortUid()}",
            Name = $"Test Role {ShortUid()}",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        db.RolePermissions.Add(new RolePermissionEntity
        {
            RoleId = role.Id,
            ModuleId = module.Id,
            PermissionMask = 3
        });
        await db.SaveChangesAsync();

        // Act: revoke create (keep read)
        var request = new RolePermissionUpsert
        {
            RoleId = role.Id,
            Modules =
            {
                new ModulePermissionInputMessage
                {
                    ModuleId = module.Id,
                    Actions =
                    {
                        new ActionPermissionInputMessage { ActionCode = "read", IsGranted = true },
                        new ActionPermissionInputMessage { ActionCode = "create", IsGranted = false }
                    }
                }
            }
        };
        var result = await service.UpsertRolePermissionsAsync(request);

        // Assert
        Assert.True(result.ShouldSucceed().Success);

        var permissions = (await service.GetModulePermissionsAsync(
            new ModuleParams { RoleId = role.Id })).ShouldSucceed();
        var moduleDto = Assert.Single(permissions.Modules, m => m.ModuleId == module.Id);
        Assert.Equal(2, moduleDto.Actions.Count);
        Assert.Equal(1, moduleDto.Actions.First(a => a.ActionCode == "read").PermissionMask);
        Assert.Equal(0, moduleDto.Actions.First(a => a.ActionCode == "create").PermissionMask);
    }
}
