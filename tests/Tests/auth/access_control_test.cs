using System.IdentityModel.Tokens.Jwt;
using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Infrastructure.Persistence;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Contracts.Protos.Common;
using Contracts.Protos.Imports;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

/// <summary>Calls the real Auth host with signed tokens, so the interceptor and the services are checked together.</summary>
[Collection("api")]
public sealed class access_control_test(host_auth host)
{
    private const string Password = "Password123!";
    private const string FullAccess = TestAccessToken.FullAccess;
    private const string FullAccessRequired = "full_access_required";
    private const string SystemRoleReadOnly = "system_role_read_only";
    private const string StrongerAccount = "stronger_account";
    private const string PermissionNotHeld = "permission_not_held";

    // ===================== Rights in the access token =====================

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task full_access_role_counts_only_while_it_is_active(bool isActive)
    {
        var role = await AddRoleAsync(grantAll: true, isActive: isActive);
        var user = await AddUserAsync(role);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        var login = (await service.LoginAsync(
            new LoginCredential { Username = user.Username, Password = Password })).ShouldSucceed();
        var refresh = (await service.RefreshAsync(
            new TokenRefresh { RefreshToken = login.RefreshToken })).ShouldSucceed();

        foreach (var token in new[] { login.AccessToken, refresh.AccessToken })
        {
            var claims = new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.ToList();
            Assert.Equal(isActive, claims.Any(claim => claim.Type == FullAccess && claim.Value == "true"));
            if (!isActive) Assert.DoesNotContain(claims, claim => claim.Type == "perm");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task permissions_of_a_module_count_only_while_it_is_active(bool isActive)
    {
        var role = await AddRoleAsync();
        var module = await AddModulePermissionAsync(role, isActive);
        var user = await AddUserAsync(role);
        await using var scope = host.Host.Services.CreateAsyncScope();

        var login = (await scope.ServiceProvider.GetRequiredService<IAuthService>().LoginAsync(
            new LoginCredential { Username = user.Username, Password = Password })).ShouldSucceed();

        var permissions = new JwtSecurityTokenHandler().ReadJwtToken(login.AccessToken).Claims
            .Where(claim => claim.Type == "perm").Select(claim => claim.Value);
        Assert.Equal(isActive ? [$"{module}:1"] : [], permissions);
    }

    // ===================== Built-in and full-access roles =====================

    [Theory]
    [InlineData(true, FullAccess, SystemRoleReadOnly)]
    [InlineData(true, "roles:15", FullAccessRequired)]
    [InlineData(false, "roles:15", FullAccessRequired)]
    public async Task protected_roles_cannot_be_changed(bool isSystem, string permission, string expectedCode)
    {
        var role = await AddRoleAsync(isSystem: isSystem, grantAll: true);
        var ordinary = await AddRoleAsync();
        var headers = Headers(permission);

        ResponseResult?[] results =
        [
            (await Roles.UpdateRoleAsync(new RoleUpdate { Id = role.Id, IsActive = false }, headers)).Result,
            (await Roles.DeleteRoleAsync(new RoleLookup { Id = role.Id }, headers)).Result,
            (await Roles.DeleteRolesAsync(new BatchDeletion { Ids = { ordinary.Id, role.Id } }, headers)).Result,
            (await Permissions.UpsertRolePermissionsAsync(new RolePermissionUpsert { RoleId = role.Id }, headers)).Result
        ];

        Assert.All(results, result => AssertForbidden(result, expectedCode));
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        Assert.Equal(2, await db.Roles.CountAsync(item =>
            (item.Id == role.Id || item.Id == ordinary.Id) && item.IsActive && item.DeletedAt == null));
    }

    /// <summary>One nameless role stops the roles and permissions pages for everybody.</summary>
    [Theory]
    [InlineData("", "Name", "code")]
    [InlineData("  ", "Name", "code")]
    [InlineData("CODE", "", "name")]
    [InlineData("CODE", "  ", "name")]
    public async Task role_cannot_be_created_without_a_code_and_a_name(string code, string name, string target)
    {
        var created = await Roles.CreateRoleAsync(new RoleCreation { Code = code, Name = name }, Headers("roles:2"));

        Assert.Equal(400, created.Result?.StatusCode);
        Assert.Equal(target, Assert.Single(created.Result!.Errors).Target);
    }

    /// <summary>A nameless account can be signed in to with an empty form.</summary>
    [Theory]
    [InlineData("", "name", Password, "email")]
    [InlineData("  ", "name", Password, "email")]
    [InlineData("mail", "", Password, "username")]
    [InlineData("mail", "  ", Password, "username")]
    [InlineData("mail", "name", "", "password")]
    [InlineData("mail", "name", "12345", "password")]
    public async Task account_cannot_be_created_without_what_signing_in_needs(
        string email, string username, string password, string target)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        if (email == "mail") email = $"{suffix}@x.com";
        if (username == "name") username = $"u_{suffix}";
        await using var scope = host.Host.Services.CreateAsyncScope();

        var created = await Users.CreateUserAsync(
            new UserCreation { Email = email, Username = username, DisplayName = "An", Password = password },
            Headers("users:2"));
        var registered = await scope.ServiceProvider.GetRequiredService<IAuthService>().RegisterAsync(
            new Registration { Email = email, Username = username, DisplayName = "An", Password = password });

        Assert.Equal(400, created.Result?.StatusCode);
        Assert.Equal(target, Assert.Single(created.Result!.Errors).Target);
        var error = Assert.Single(registered.Errors);
        Assert.Equal((400, target), (error.StatusCode, error.Target));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task empty_sign_in_form_never_opens_an_account(bool hasUsername)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var username = hasUsername ? $"u_{Guid.NewGuid():N}"[..12] : "";
        db.Users.Add(new UserEntity
        {
            Email = "", Username = username, DisplayName = "", PasswordHash = PasswordHasher.Hash(""), IsActive = true,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var login = await scope.ServiceProvider.GetRequiredService<IAuthService>().LoginAsync(
            new LoginCredential { Username = username });

        Assert.Equal(401, Assert.Single(login.Errors).StatusCode);
    }

    [Fact]
    public async Task ordinary_role_can_be_changed_with_role_permissions()
    {
        var role = await AddRoleAsync();

        var updated = await Roles.UpdateRoleAsync(
            new RoleUpdate { Id = role.Id, Name = $"Renamed {role.Code}", IsActive = true }, Headers("roles:4"));
        var deleted = await Roles.DeleteRoleAsync(new RoleLookup { Id = role.Id }, Headers("roles:8"));

        Assert.Null(updated.Result);
        Assert.Null(deleted.Result);
    }

    [Fact]
    public async Task full_access_role_can_be_changed_by_a_person_with_full_access()
    {
        var role = await AddRoleAsync(grantAll: true);

        var updated = await Roles.UpdateRoleAsync(
            new RoleUpdate { Id = role.Id, IsActive = false }, Headers(FullAccess));

        Assert.Null(updated.Result);
    }

    // ===================== Assigning roles =====================

    [Theory]
    [InlineData("users:4", false)]
    [InlineData("roles:4", false)]
    [InlineData("users:4,roles:4", true)]
    [InlineData(FullAccess, true)]
    public async Task assigning_roles_needs_update_rights_on_users_and_roles(string permissions, bool allowed)
    {
        var role = await AddRoleAsync();
        var user = await AddUserAsync();

        var status = await StatusAsync(async () => (await Users.UpsertRolesAsync(
            new UserRoleUpsert { UserId = user.Id, RoleIds = { role.Id } }, Headers(permissions))).Result);

        Assert.Equal(allowed ? 200 : 403, status);
        Assert.Equal(allowed ? [role.Id] : [], await AssignedRolesAsync(user.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task full_access_role_is_handed_out_only_by_a_person_with_full_access(bool roleIsActive)
    {
        var role = await AddRoleAsync(grantAll: true, isActive: roleIsActive);
        var user = await AddUserAsync();
        var request = new UserRoleUpsert { UserId = user.Id, RoleIds = { role.Id } };

        var refused = await Users.UpsertRolesAsync(request, Headers("users:15,roles:15"));
        AssertForbidden(refused.Result, FullAccessRequired);
        Assert.Empty(await AssignedRolesAsync(user.Id));

        var accepted = await Users.UpsertRolesAsync(request, Headers(FullAccess));
        Assert.Null(accepted.Result);
        Assert.Equal([role.Id], await AssignedRolesAsync(user.Id));
    }

    // ===================== Accounts with full access =====================

    [Fact]
    public async Task account_with_full_access_is_changed_only_by_a_person_with_full_access()
    {
        var admin = await AddUserAsync(await AddRoleAsync(grantAll: true));
        var reader = await AddUserAsync();
        var headers = Headers("users:15,roles:15");

        // Changing the e-mail address is enough to reset the password and sign in as that person.
        ResponseResult?[] results =
        [
            (await Users.UpdateUserAsync(
                new UserUpdate { Id = admin.Id, Email = "taken-over@x.com", IsActive = true }, headers)).Result,
            (await Users.UpdateUserAsync(new UserUpdate { Id = admin.Id, IsActive = false }, headers)).Result,
            (await Users.UpsertRolesAsync(new UserRoleUpsert { UserId = admin.Id }, headers)).Result,
            (await Users.DeleteUserAsync(new UserLookup { Id = admin.Id }, headers)).Result,
            (await Users.DeleteUsersAsync(new BatchDeletion { Ids = { reader.Id, admin.Id } }, headers)).Result
        ];

        Assert.All(results, result => AssertForbidden(result, FullAccessRequired));
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var saved = await db.Users.Include(user => user.UserRoles).SingleAsync(user => user.Id == admin.Id);
        Assert.Equal((admin.Email, true, 1), (saved.Email, saved.IsActive, saved.UserRoles.Count));
        Assert.True(await db.Users.AnyAsync(user => user.Id == reader.Id));

        var byAdmin = await Users.UpdateUserAsync(
            new UserUpdate { Id = admin.Id, DisplayName = "Renamed", IsActive = true }, Headers(FullAccess));
        Assert.Null(byAdmin.Result);
    }

    [Fact]
    public async Task ordinary_account_is_changed_with_user_permissions()
    {
        var user = await AddUserAsync(await AddRoleAsync());

        var updated = await Users.UpdateUserAsync(
            new UserUpdate { Id = user.Id, DisplayName = "Renamed", IsActive = true }, Headers("users:4"));
        var deleted = await Users.DeleteUserAsync(new UserLookup { Id = user.Id }, Headers("users:8"));

        Assert.Null(updated.Result);
        Assert.Null(deleted.Result);
    }

    // ===================== Nobody gives more than they have =====================

    [Theory]
    [InlineData("roles:4", PermissionNotHeld)]
    [InlineData("roles:4,own:1", PermissionNotHeld)]
    [InlineData("roles:4,own:4", null)]
    [InlineData(FullAccess, null)]
    public async Task permissions_are_given_only_by_a_person_who_has_them(string permissions, string? expectedError)
    {
        var role = await AddRoleAsync();
        var module = await AddModuleAsync(role, mask: 1);
        var headers = await SignInAsync(permissions.Replace("own", module.Code));

        var saved = await SetPermissionsAsync(role, module, headers, ("read", true), ("update", true));

        if (expectedError != null) AssertForbidden(saved.Result, expectedError);
        else Assert.Null(saved.Result);
        Assert.Equal(expectedError == null ? 5 : 1, await MaskAsync(role, module));
    }

    [Fact]
    public async Task permissions_a_role_already_has_can_be_kept_or_taken_away_by_a_person_without_them()
    {
        var role = await AddRoleAsync();
        var module = await AddModuleAsync(role, mask: 5);

        var saved = await SetPermissionsAsync(
            role, module, await SignInAsync("roles:4"), ("read", false), ("update", true));

        Assert.Null(saved.Result);
        Assert.Equal(4, await MaskAsync(role, module));
    }

    [Theory]
    [InlineData("users:4,roles:4,own:1", PermissionNotHeld)]
    [InlineData("users:4,roles:4,own:5", null)]
    [InlineData(FullAccess, null)]
    public async Task roles_are_given_only_by_a_person_who_has_their_permissions(string permissions, string? expectedError)
    {
        var (kept, stronger) = (await AddRoleAsync(), await AddRoleAsync());
        var module = await AddModuleAsync(stronger, mask: 4);
        // A role the person already has may stay, whatever it allows.
        await AddModulePermissionAsync(kept, isActive: true, mask: 8);
        var user = await AddUserAsync(kept);

        var result = (await Users.UpsertRolesAsync(
            new UserRoleUpsert { UserId = user.Id, RoleIds = { kept.Id, stronger.Id } },
            await SignInAsync(permissions.Replace("own", module.Code)))).Result;

        if (expectedError != null) AssertForbidden(result, expectedError);
        else Assert.Null(result);
        Assert.Equal(expectedError == null, (await AssignedRolesAsync(user.Id)).Contains(stronger.Id));
    }

    [Theory]
    [InlineData("roles:4", true, PermissionNotHeld)]
    [InlineData("roles:4", false, null)]
    [InlineData("roles:4,own:4", true, null)]
    public async Task switched_off_role_is_switched_on_only_by_a_person_who_has_its_permissions(
        string permissions, bool switchOn, string? expectedError)
    {
        var role = await AddRoleAsync(isActive: false);
        var module = await AddModuleAsync(role, mask: 4);
        permissions = permissions.Replace("own", module.Code);

        var updated = (await Roles.UpdateRoleAsync(
            new RoleUpdate { Id = role.Id, IsActive = switchOn }, await SignInAsync(permissions))).Result;
        var request = new RoleImportBatch { Context = Context(await AddRequesterAsync(permissions)) };
        request.Rows.Add(new RoleImportRow { RowNumber = 2, Code = role.Code, Name = role.Name, IsActive = switchOn });
        await SaveAsync(db => db.Roles.Single(item => item.Id == role.Id).IsActive = false);
        var imported = await Imports.ImportRolesAsync(request, ServiceHeaders());

        if (expectedError != null) AssertForbidden(updated, expectedError);
        else Assert.Null(updated);
        AssertRow(imported, expectedError);
    }

    [Theory]
    [InlineData("users:6,roles:4", PermissionNotHeld)]
    [InlineData("users:6,roles:4,own:4", null)]
    public async Task user_import_gives_only_permissions_that_the_requester_has(string permissions, string? expectedError)
    {
        var role = await AddRoleAsync();
        var module = await AddModuleAsync(role, mask: 4);
        var row = NewRow(2);
        row.RoleCodes.Add(role.Code);

        var result = await Imports.ImportUsersAsync(
            Batch(await AddRequesterAsync(permissions.Replace("own", module.Code)), row), ServiceHeaders());

        AssertRow(result, expectedError);
    }

    // ===================== E-mail of a stronger account =====================

    // Whoever changes the e-mail address can reset the password and sign in with all rights of the account.
    [Theory]
    [InlineData("users:4", true, StrongerAccount)]
    [InlineData("users:4", false, StrongerAccount)]
    [InlineData("users:4,roles:4,own:1", true, StrongerAccount)]
    [InlineData("users:4,own:4", true, null)]
    [InlineData(FullAccess, true, null)]
    public async Task email_is_changed_only_by_a_person_who_has_the_permissions_of_the_account(
        string permissions, bool roleIsActive, string? expectedError)
    {
        var role = await AddRoleAsync(isActive: roleIsActive);
        var module = await AddModuleAsync(role, mask: 4);
        var user = await AddUserAsync(role);
        var headers = await SignInAsync(permissions.Replace("own", module.Code));
        var email = $"{Uid()}@x.com";

        // The form sends the address that the account has along with every other change.
        var renamed = await Users.UpdateUserAsync(
            new UserUpdate { Id = user.Id, Email = user.Email, DisplayName = "Renamed", IsActive = true }, headers);
        var changed = (await Users.UpdateUserAsync(
            new UserUpdate { Id = user.Id, Email = email, IsActive = true }, headers)).Result;

        Assert.Null(renamed.Result);
        if (expectedError != null) AssertForbidden(changed, expectedError);
        else Assert.Null(changed);
        Assert.Equal((expectedError == null ? email : user.Email, "Renamed"), await EmailAndNameAsync(user.Id));
    }

    [Fact]
    public async Task own_email_can_be_changed_whatever_the_account_allows()
    {
        var role = await AddRoleAsync(isActive: false);
        await AddModuleAsync(role, mask: 4);
        var user = await AddUserAsync(role);
        var email = $"{Uid()}@x.com";

        var changed = await Users.UpdateUserAsync(
            new UserUpdate { Id = user.Id, Email = email, IsActive = true }, TestAccessToken.Headers("users:4", user.Id));

        Assert.Null(changed.Result);
        Assert.Equal(email, (await EmailAndNameAsync(user.Id)).Email);
    }

    [Theory]
    [InlineData("users:6", StrongerAccount)]
    [InlineData("users:6,own:4", null)]
    [InlineData(FullAccess, null)]
    public async Task user_import_changes_an_email_only_for_a_person_who_has_the_permissions_of_the_account(
        string permissions, string? expectedError)
    {
        var role = await AddRoleAsync();
        var module = await AddModuleAsync(role, mask: 4);
        var (renamed, moved) = (await AddUserAsync(role), await AddUserAsync(role));
        var (sameEmail, newEmail) = (NewRow(2), NewRow(3));
        (sameEmail.Username, sameEmail.Email) = (renamed.Username, renamed.Email);
        newEmail.Username = moved.Username;

        var result = await Imports.ImportUsersAsync(
            Batch(await AddRequesterAsync(permissions.Replace("own", module.Code)), sameEmail, newEmail), ServiceHeaders());

        AssertRow(result, expectedError);
        Assert.Equal((renamed.Email, "Imported"), await EmailAndNameAsync(renamed.Id));
        Assert.Equal(
            expectedError == null ? (newEmail.Email, "Imported") : (moved.Email, moved.DisplayName),
            await EmailAndNameAsync(moved.Id));
    }

    // ===================== Import =====================

    [Theory]
    [InlineData("posts:6", false)]
    [InlineData("posts:22", true)]
    [InlineData(FullAccess, true)]
    public async Task post_import_learns_whether_the_requester_may_publish(string permissions, bool expected)
    {
        var references = await Imports.ResolveUsersAsync(
            new UserReferenceQuery { RequestedBy = await AddRequesterAsync(permissions) }, ServiceHeaders());

        Assert.Equal(expected, references.RequesterMayPublish);
    }

    [Theory]
    [InlineData("users:6", false, "role_assignment_forbidden")]
    [InlineData("users:6,roles:4", false, null)]
    [InlineData("users:6,roles:4", true, FullAccessRequired)]
    [InlineData(FullAccess, true, null)]
    public async Task user_import_gives_roles_only_within_the_rights_of_the_requester(
        string requesterPermissions, bool grantAll, string? expectedError)
    {
        var requester = await AddRequesterAsync(requesterPermissions);
        var role = await AddRoleAsync(grantAll: grantAll);
        var row = NewRow(2);
        row.RoleCodes.Add(role.Code);

        var result = await Imports.ImportUsersAsync(Batch(requester, row), ServiceHeaders());

        Assert.True(result.Result.Success);
        AssertRow(result, expectedError);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var saved = await db.Users.Include(user => user.UserRoles)
            .SingleOrDefaultAsync(user => user.Username == row.Username);
        if (expectedError != null) Assert.Null(saved);
        else Assert.Equal(role.Id, Assert.Single(saved!.UserRoles).RoleId);
    }

    [Theory]
    [InlineData("users:6,roles:4", FullAccessRequired)]
    [InlineData(FullAccess, null)]
    public async Task user_import_changes_an_account_with_full_access_only_for_a_person_with_full_access(
        string requesterPermissions, string? expectedError)
    {
        var requester = await AddRequesterAsync(requesterPermissions);
        var admin = await AddUserAsync(await AddRoleAsync(grantAll: true));
        var row = NewRow(2);
        row.Username = admin.Username;

        var result = await Imports.ImportUsersAsync(Batch(requester, row), ServiceHeaders());

        AssertRow(result, expectedError);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var saved = await scope.ServiceProvider.GetRequiredService<AuthDbContext>()
            .Users.SingleAsync(user => user.Id == admin.Id);
        Assert.Equal(expectedError == null ? row.Email : admin.Email, saved.Email);
    }

    [Fact]
    public async Task user_import_without_roles_needs_no_role_permission()
    {
        var requester = await AddRequesterAsync("users:6");
        var user = await AddUserAsync(await AddRoleAsync());
        var update = NewRow(3);
        update.Username = user.Username;

        var result = await Imports.ImportUsersAsync(Batch(requester, NewRow(2), update), ServiceHeaders());

        Assert.Equal((1, 1, 0), (result.Created, result.Updated, result.Failed));
    }

    [Theory]
    [InlineData("roles:6", FullAccessRequired)]
    [InlineData(FullAccess, null)]
    public async Task role_import_changes_a_full_access_role_only_for_a_person_with_full_access(
        string requesterPermissions, string? expectedError)
    {
        var requester = await AddRequesterAsync(requesterPermissions);
        var role = await AddRoleAsync(grantAll: true);
        var request = new RoleImportBatch { Context = Context(requester) };
        request.Rows.Add(new RoleImportRow { RowNumber = 2, Code = role.Code, Name = role.Name, IsActive = false });

        var result = await Imports.ImportRolesAsync(request, ServiceHeaders());

        AssertRow(result, expectedError);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var saved = await scope.ServiceProvider.GetRequiredService<AuthDbContext>()
            .Roles.SingleAsync(item => item.Id == role.Id);
        Assert.Equal(expectedError != null, saved.IsActive);
    }

    // ===================== Helpers =====================

    private UserGrpcService.UserGrpcServiceClient Users => new(Channel());
    private RoleGrpcService.RoleGrpcServiceClient Roles => new(Channel());
    private PermissionGrpcService.PermissionGrpcServiceClient Permissions => new(Channel());
    private AuthImportGrpcService.AuthImportGrpcServiceClient Imports => new(Channel());

    private GrpcChannel Channel() => GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
    {
        HttpHandler = host.Host.Server.CreateHandler()
    });

    private static Metadata ServiceHeaders() =>
        new() { { ExportSourceOptions.KeyHeader, TestSecurityConfiguration.ExportServiceKey } };

    private static Metadata Headers(string permissions) => TestAccessToken.Headers(permissions);

    /// <summary>The interceptor refuses with a gRPC status, the services with a result that is absent on success.</summary>
    private static async Task<int> StatusAsync(Func<Task<ResponseResult?>> call)
    {
        try
        {
            return (await call())?.StatusCode ?? 200;
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.PermissionDenied)
        {
            return 403;
        }
    }

    private static void AssertForbidden(ResponseResult? result, string code)
    {
        Assert.NotNull(result);
        Assert.Equal((false, 403), (result.Success, result.StatusCode));
        Assert.Equal(code, Assert.Single(result.Errors).Code);
    }

    private static void AssertRow(ImportBatchResult result, string? expectedError)
    {
        Assert.Equal(expectedError == null ? 0 : 1, result.Failed);
        Assert.Equal(expectedError == null ? [] : [expectedError], result.Errors.Select(error => error.Code));
    }

    private static string Uid() => Guid.NewGuid().ToString("N")[..12];

    private static UserImportRow NewRow(long rowNumber)
    {
        var id = Uid();
        return new UserImportRow
        {
            RowNumber = rowNumber,
            Email = $"{id}@x.com",
            Username = $"u_{id}",
            DisplayName = "Imported",
            Password = Password
        };
    }

    private static UserImportBatch Batch(long requester, params UserImportRow[] rows)
    {
        var request = new UserImportBatch { Context = Context(requester) };
        request.Rows.AddRange(rows);
        return request;
    }

    private static ImportBatchContext Context(long requester) => new()
    {
        JobId = Random.Shared.NextInt64(1, long.MaxValue),
        BatchIndex = 0,
        Mode = "continue",
        RequestedBy = requester
    };

    private async Task<RoleEntity> AddRoleAsync(bool isSystem = false, bool grantAll = false, bool isActive = true)
    {
        var id = Uid();
        var role = new RoleEntity
        {
            Code = $"role-{id}",
            Name = $"Role {id}",
            IsSystem = isSystem,
            IsActive = isActive,
            GrantAllPermissions = grantAll,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await SaveAsync(db => db.Roles.Add(role));
        return role;
    }

    private async Task<UserEntity> AddUserAsync(params RoleEntity[] roles)
    {
        var id = Uid();
        var user = new UserEntity
        {
            Email = $"{id}@x.com",
            Username = $"u_{id}",
            DisplayName = "Access control",
            PasswordHash = PasswordHasher.Hash(Password),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            UserRoles = roles.Select(role => new UserRoleEntity { RoleId = role.Id, CreatedAt = DateTime.UtcNow }).ToList()
        };
        await SaveAsync(db => db.Users.Add(user));
        return user;
    }

    /// <summary>Import batches carry only the id of the requester, whose rights come from the database.</summary>
    private async Task<long> AddRequesterAsync(string permissions)
    {
        var role = await AddRoleAsync(grantAll: permissions == FullAccess);
        if (permissions != FullAccess)
            foreach (var permission in permissions.Split(','))
            {
                var parts = permission.Split(':');
                await AddModulePermissionAsync(role, isActive: true, parts[0], long.Parse(parts[1]));
            }
        return (await AddUserAsync(role)).Id;
    }

    private async Task<string> AddModulePermissionAsync(
        RoleEntity role, bool isActive, string? code = null, long mask = 1)
    {
        code ??= $"mod_{Uid()}";
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var module = await db.Modules.SingleOrDefaultAsync(item => item.Code == code);
        if (module == null)
            db.Modules.Add(module = new ModuleEntity
            {
                Code = code,
                Name = code,
                IsActive = isActive,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();
        db.RolePermissions.Add(new RolePermissionEntity { RoleId = role.Id, ModuleId = module.Id, PermissionMask = mask });
        await db.SaveChangesAsync();
        return code;
    }

    /// <summary>A module with the actions read and update, of which the role has <paramref name="mask"/>.</summary>
    private async Task<ModuleEntity> AddModuleAsync(RoleEntity role, long mask)
    {
        var code = await AddModulePermissionAsync(role, isActive: true, mask: mask);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var module = await db.Modules.SingleAsync(item => item.Code == code);
        foreach (var (action, bit) in new[] { ("read", 1L), ("update", 4L) })
        {
            var entity = await db.Actions.SingleOrDefaultAsync(item => item.Code == action) ?? new ActionEntity
            {
                Code = action, Name = action, BitValue = bit, IsActive = true,
                CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
            };
            db.ModuleActions.Add(new ModuleActionEntity { ModuleId = module.Id, Action = entity });
        }
        await db.SaveChangesAsync();
        return module;
    }

    /// <summary>What a person may give is read from the database, so the account must exist.</summary>
    private async Task<Metadata> SignInAsync(string permissions) =>
        TestAccessToken.Headers(permissions, await AddRequesterAsync(permissions));

    private async Task<UpsertRolePermissionsResult> SetPermissionsAsync(
        RoleEntity role, ModuleEntity module, Metadata headers, params (string Action, bool Granted)[] actions)
    {
        var input = new ModulePermissionInputMessage { ModuleId = module.Id };
        input.Actions.AddRange(actions.Select(item =>
            new ActionPermissionInputMessage { ActionCode = item.Action, IsGranted = item.Granted }));
        return await Permissions.UpsertRolePermissionsAsync(
            new RolePermissionUpsert { RoleId = role.Id, Modules = { input } }, headers);
    }

    private async Task<long> MaskAsync(RoleEntity role, ModuleEntity module)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AuthDbContext>().RolePermissions
            .Where(item => item.RoleId == role.Id && item.ModuleId == module.Id)
            .Select(item => item.PermissionMask).SingleOrDefaultAsync();
    }

    private async Task<(string Email, string Name)> EmailAndNameAsync(long userId)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<AuthDbContext>().Users.SingleAsync(item => item.Id == userId);
        return (user.Email, user.DisplayName);
    }

    private async Task SaveAsync(Action<AuthDbContext> change)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        change(db);
        await db.SaveChangesAsync();
    }

    private async Task<List<long>> AssignedRolesAsync(long userId)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AuthDbContext>().UserRoles
            .Where(item => item.UserId == userId).Select(item => item.RoleId).ToListAsync();
    }
}
