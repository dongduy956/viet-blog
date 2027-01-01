using System.Text.Json;
using Contracts.Common;
using Contracts.Protos.Auth;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Reporting.Domain.Entities;
using Reporting.Domain.Interfaces;

namespace Reporting.Application.Services;

public sealed class IdentityDashboardService(
    IReportingUnitOfWork unitOfWork,
    ICurrentUser currentUser)
{
    public async Task<ServiceResult<AdminIdentityDashboard>> GetAsync(
        AdminIdentityDashboardQuery request,
        CancellationToken cancellationToken = default)
    {
        var canReadUsers = currentUser.HasPermission("users:1");
        var canReadRoles = currentUser.HasPermission("roles:1");
        var period = new ReportPeriod(request.Days);
        var topLimit = Math.Clamp(request.TopLimit > 0 ? request.TopLimit : 5, 3, 10);
        var response = new AdminIdentityDashboard
        {
            GeneratedAt = period.Now.ToString("O"),
            Days = period.Days,
            CanReadUsers = canReadUsers,
            CanReadRoles = canReadRoles
        };

        Dictionary<DateTime, long> newUsers = [];
        Dictionary<DateTime, long> loggedInUsers = [];

        if (canReadUsers)
        {
            var users = unitOfWork.Users.Query().AsNoTracking();
            response.TotalUsers = await users.LongCountAsync(cancellationToken);
            response.ActiveUsers = await users.LongCountAsync(user => user.IsActive, cancellationToken);
            response.InactiveUsers = response.TotalUsers - response.ActiveUsers;
            response.ConfirmedUsers = await users.LongCountAsync(
                user => user.IsEmailConfirmed,
                cancellationToken);
            response.NewUsersInPeriod = await users.LongCountAsync(
                user => user.CreatedAt >= period.Start,
                cancellationToken);
            response.PreviousNewUsers = await users.LongCountAsync(
                user => user.CreatedAt >= period.PreviousStart && user.CreatedAt < period.Start,
                cancellationToken);
            response.LoggedInUsersInPeriod = await users.LongCountAsync(
                user => user.LastLoginAt >= period.Start,
                cancellationToken);

            newUsers = await users
                .Where(user => user.CreatedAt >= period.Start && user.CreatedAt <= period.Now)
                .GroupBy(user => user.CreatedAt.AddHours(ReportPeriod.OffsetHours).Date)
                .Select(group => new { Date = group.Key, Count = group.LongCount() })
                .ToDictionaryAsync(item => item.Date, item => item.Count, cancellationToken);
            loggedInUsers = await users
                .Where(user => user.LastLoginAt >= period.Start && user.LastLoginAt <= period.Now)
                .GroupBy(user => user.LastLoginAt!.Value.AddHours(ReportPeriod.OffsetHours).Date)
                .Select(group => new { Date = group.Key, Count = group.LongCount() })
                .ToDictionaryAsync(item => item.Date, item => item.Count, cancellationToken);
        }

        if (canReadRoles)
        {
            var roles = unitOfWork.Roles.Query().AsNoTracking();
            response.TotalRoles = await roles.LongCountAsync(cancellationToken);
            response.ActiveRoles = await roles.LongCountAsync(role => role.IsActive, cancellationToken);
            response.SystemRoles = await roles.LongCountAsync(role => role.IsSystem, cancellationToken);
            response.PrivilegedRoles = await roles.LongCountAsync(
                role => role.GrantAllPermissions,
                cancellationToken);

            var roleRows = await roles
                .Select(role => new { role.Id, role.Name, role.Code })
                .ToListAsync(cancellationToken);
            var userRoleIds = await unitOfWork.Users.Query()
                .AsNoTracking()
                .Select(user => user.RoleIdsJson)
                .ToListAsync(cancellationToken);
            var roleUsage = CountRoleUsage(userRoleIds);

            response.TopRoles.AddRange(roleRows
                .Select(role => new RoleUsageSummary
                {
                    Id = role.Id,
                    Name = role.Name,
                    Code = role.Code,
                    UserCount = roleUsage.GetValueOrDefault(role.Id)
                })
                .OrderByDescending(role => role.UserCount)
                .ThenBy(role => role.Name)
                .Take(topLimit));
        }

        foreach (var date in period.Dates)
        {
            response.Activity.Add(new IdentityActivityDay
            {
                Date = date.ToString("yyyy-MM-dd"),
                NewUsers = newUsers.GetValueOrDefault(date),
                Logins = loggedInUsers.GetValueOrDefault(date)
            });
        }

        return ServiceResult<AdminIdentityDashboard>.Success(response);
    }

    private static Dictionary<long, long> CountRoleUsage(IEnumerable<string> roleIdsJson)
    {
        var counts = new Dictionary<long, long>();

        foreach (var json in roleIdsJson)
        {
            foreach (var roleId in DeserializeRoleIds(json).Distinct())
                counts[roleId] = counts.GetValueOrDefault(roleId) + 1;
        }

        return counts;
    }

    private static long[] DeserializeRoleIds(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<long[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
