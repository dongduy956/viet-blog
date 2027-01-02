using System.Globalization;
using Auth.Application.Interfaces;
using Auth.Domain.Interfaces;
using Contracts.Protos.Auth;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;

namespace Auth.Application.Services;

public sealed class AuditLogService(IAuthUnitOfWork uow) : IAuditLogService
{
    public async Task<ServiceResult<AuditLogCatalog>> ListAsync(
        AuditLogQuery request, CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 50, 1, 100);
        var query = uow.AuditLogs.Query().AsNoTracking();
        if (request.ActorId > 0) query = query.Where(log => log.ActorId == request.ActorId);
        if (request.EntityId > 0) query = query.Where(log => log.EntityId == request.EntityId);
        if (request.BeforeId > 0) query = query.Where(log => log.Id < request.BeforeId);
        if (!string.IsNullOrWhiteSpace(request.Module)) query = query.Where(log => log.Module == request.Module.Trim());
        if (!string.IsNullOrWhiteSpace(request.Action))
        {
            var action = request.Action.Trim().ToLower();
            query = query.Where(log => log.Action.ToLower().Contains(action));
        }
        if (!TryReadTime(request.From, out var from) || !TryReadTime(request.To, out var to))
            return ServiceResult<AuditLogCatalog>.Failure(
                ServiceError.Validation("The time range is invalid", "from", "invalid_time_range"));
        if (from != null) query = query.Where(log => log.CreatedAt >= from);
        if (to != null) query = query.Where(log => log.CreatedAt < to);

        var logs = await query.OrderByDescending(log => log.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var response = new AuditLogCatalog { HasMore = logs.Count > limit };
        var actorIds = logs.Where(log => log.ActorId > 0).Select(log => log.ActorId!.Value).Distinct().ToArray();
        // Also people whose account was deleted.
        var actors = await uow.Users.Query().IgnoreQueryFilters().AsNoTracking()
            .Where(user => actorIds.Contains(user.Id))
            .Select(user => new { user.Id, user.DisplayName, user.Username })
            .ToDictionaryAsync(user => user.Id, cancellationToken);
        foreach (var log in logs.Take(limit))
        {
            var actor = actors.GetValueOrDefault(log.ActorId ?? 0);
            response.Logs.Add(new AuditLogMessage
            {
                Id = log.Id,
                ActorId = log.ActorId ?? 0,
                ActorName = actor?.DisplayName ?? string.Empty,
                ActorUsername = actor?.Username ?? string.Empty,
                Action = log.Action,
                Module = log.Module,
                EntityId = log.EntityId ?? 0,
                Details = log.Details ?? string.Empty,
                IpAddress = log.IpAddress ?? string.Empty,
                UserAgent = log.UserAgent ?? string.Empty,
                CreatedAt = log.CreatedAt.ToString("O")
            });
        }
        return ServiceResult<AuditLogCatalog>.Success(response);
    }

    private static bool TryReadTime(string value, out DateTime? time)
    {
        time = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            return false;
        time = parsed.UtcDateTime;
        return true;
    }
}
