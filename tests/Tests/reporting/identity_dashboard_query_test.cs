using Contracts.Protos.Auth;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Application.Services;
using Reporting.Domain.Entities;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[Collection("reporting_api")]
public sealed class identity_dashboard_query_test(host_reporting host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task returns_identity_counts_and_zero_fills_activity()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;

        db.Users.AddRange(
            User(1, today, isActive: true, isEmailConfirmed: true, lastLoginAt: today),
            User(2, today.AddDays(-2), isActive: true, isEmailConfirmed: false, lastLoginAt: today.AddDays(-2)),
            User(3, today.AddDays(-10), isActive: false, isEmailConfirmed: true),
            User(4, today.AddDays(-40), isActive: false, isEmailConfirmed: false, lastLoginAt: today.AddDays(-40)));
        db.Roles.AddRange(
            Role(1, "admin", "Admin", isActive: true, isSystem: true, grantAllPermissions: true),
            Role(2, "editor", "Editor", isActive: true),
            Role(3, "archived", "Archived", isActive: false));
        await db.SaveChangesAsync();

        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "users:1", "roles:1");
        var service = scope.ServiceProvider.GetRequiredService<IdentityDashboardService>();
        var result = await service.GetAsync(new AdminIdentityDashboardQuery { Days = 7, TopLimit = 3 });

        Assert.True(result.IsSuccess, string.Join("; ", result.ErrorMessages));
        var dashboard = Assert.IsType<AdminIdentityDashboard>(result.Value);
        Assert.True(dashboard.CanReadUsers);
        Assert.True(dashboard.CanReadRoles);
        Assert.Equal(4, dashboard.TotalUsers);
        Assert.Equal(2, dashboard.ActiveUsers);
        Assert.Equal(2, dashboard.InactiveUsers);
        Assert.Equal(2, dashboard.ConfirmedUsers);
        Assert.Equal(2, dashboard.NewUsersInPeriod);
        Assert.Equal(2, dashboard.LoggedInUsersInPeriod);
        Assert.Equal(3, dashboard.TotalRoles);
        Assert.Equal(2, dashboard.ActiveRoles);
        Assert.Equal(1, dashboard.SystemRoles);
        Assert.Equal(1, dashboard.PrivilegedRoles);

        Assert.Equal(7, dashboard.Activity.Count);
        var emptyDay = Assert.Single(
            dashboard.Activity,
            item => item.Date == today.AddDays(-1).ToString("yyyy-MM-dd"));
        Assert.Equal(0, emptyDay.NewUsers);
        Assert.Equal(0, emptyDay.Logins);

        var createdAndLoginDay = Assert.Single(
            dashboard.Activity,
            item => item.Date == today.AddDays(-2).ToString("yyyy-MM-dd"));
        Assert.Equal(1, createdAndLoginDay.NewUsers);
        Assert.Equal(1, createdAndLoginDay.Logins);
    }

    [Fact]
    public async Task counts_each_role_once_per_user_and_ignores_invalid_role_json_shapes()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;

        db.Roles.AddRange(
            Role(1, "admin", "Admin"),
            Role(2, "editor", "Editor"),
            Role(3, "viewer", "Viewer"));
        db.Users.AddRange(
            User(1, today, roleIdsJson: "[1,1,2]"),
            User(2, today, roleIdsJson: "[1]"),
            User(3, today, roleIdsJson: "{}"),
            User(4, today, roleIdsJson: "null"));
        await db.SaveChangesAsync();

        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "roles:1");
        var service = scope.ServiceProvider.GetRequiredService<IdentityDashboardService>();
        var result = await service.GetAsync(new AdminIdentityDashboardQuery { Days = 7, TopLimit = 3 });

        Assert.True(result.IsSuccess, string.Join("; ", result.ErrorMessages));
        var dashboard = Assert.IsType<AdminIdentityDashboard>(result.Value);
        Assert.Collection(
            dashboard.TopRoles,
            role =>
            {
                Assert.Equal(1, role.Id);
                Assert.Equal("Admin", role.Name);
                Assert.Equal(2, role.UserCount);
            },
            role =>
            {
                Assert.Equal(2, role.Id);
                Assert.Equal("Editor", role.Name);
                Assert.Equal(1, role.UserCount);
            },
            role =>
            {
                Assert.Equal(3, role.Id);
                Assert.Equal("Viewer", role.Name);
                Assert.Equal(0, role.UserCount);
            });
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task isolates_users_and_roles_permissions(bool canReadUsers, bool canReadRoles)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;

        db.Users.Add(User(1, today, lastLoginAt: today, roleIdsJson: "[1]"));
        db.Roles.Add(Role(1, "admin", "Admin"));
        await db.SaveChangesAsync();

        var permissions = new List<string>();
        if (canReadUsers)
            permissions.Add("users:1");
        if (canReadRoles)
            permissions.Add("roles:1");

        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, permissions.ToArray());
        var service = scope.ServiceProvider.GetRequiredService<IdentityDashboardService>();
        var result = await service.GetAsync(new AdminIdentityDashboardQuery { Days = 7, TopLimit = 3 });

        Assert.True(result.IsSuccess, string.Join("; ", result.ErrorMessages));
        var dashboard = Assert.IsType<AdminIdentityDashboard>(result.Value);
        Assert.Equal(canReadUsers, dashboard.CanReadUsers);
        Assert.Equal(canReadRoles, dashboard.CanReadRoles);
        Assert.Equal(canReadUsers ? 1 : 0, dashboard.TotalUsers);
        Assert.Equal(canReadRoles ? 1 : 0, dashboard.TotalRoles);
        Assert.Equal(canReadRoles ? 1 : 0, dashboard.TopRoles.Count);
        Assert.Equal(canReadUsers ? 1 : 0, dashboard.Activity.Sum(item => item.NewUsers));
        Assert.Equal(canReadUsers ? 1 : 0, dashboard.Activity.Sum(item => item.Logins));
    }

    [Theory]
    [InlineData(0, 0, 30, 5)]
    [InlineData(1, 1, 7, 3)]
    [InlineData(999, 999, 90, 10)]
    public async Task applies_days_and_top_limit_defaults_and_clamps(
        int days,
        int topLimit,
        int expectedDays,
        int expectedTopLimit)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();

        db.Roles.AddRange(Enumerable.Range(1, 12).Select(index =>
            Role(index, $"role-{index:D2}", $"Role {index:D2}")));
        await db.SaveChangesAsync();

        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "users:1", "roles:1");
        var service = scope.ServiceProvider.GetRequiredService<IdentityDashboardService>();
        var result = await service.GetAsync(new AdminIdentityDashboardQuery
        {
            Days = days,
            TopLimit = topLimit
        });

        Assert.True(result.IsSuccess, string.Join("; ", result.ErrorMessages));
        var dashboard = Assert.IsType<AdminIdentityDashboard>(result.Value);
        Assert.Equal(expectedDays, dashboard.Days);
        Assert.Equal(expectedDays, dashboard.Activity.Count);
        Assert.Equal(expectedTopLimit, dashboard.TopRoles.Count);
    }

    private static ReportUserEntity User(
        long id,
        DateTime createdAt,
        bool isActive = true,
        bool isEmailConfirmed = true,
        DateTime? lastLoginAt = null,
        string roleIdsJson = "[]") =>
        new()
        {
            Id = id,
            Email = $"user-{id}@example.invalid",
            Username = $"user-{id}",
            DisplayName = $"User {id}",
            IsActive = isActive,
            IsEmailConfirmed = isEmailConfirmed,
            LastLoginAt = lastLoginAt,
            CreatedAt = createdAt,
            EntityUpdatedAt = createdAt,
            RoleIdsJson = roleIdsJson
        };

    private static ReportRoleEntity Role(
        long id,
        string code,
        string name,
        bool isActive = true,
        bool isSystem = false,
        bool grantAllPermissions = false) =>
        new()
        {
            Id = id,
            Code = code,
            Name = name,
            IsActive = isActive,
            IsSystem = isSystem,
            GrantAllPermissions = grantAllPermissions,
            CreatedAt = DateTime.UtcNow.Date,
            EntityUpdatedAt = DateTime.UtcNow.Date
        };
}


