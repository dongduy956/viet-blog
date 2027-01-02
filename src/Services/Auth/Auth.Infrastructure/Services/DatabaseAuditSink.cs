using Auth.Domain.Entities;
using Auth.Infrastructure.Persistence;
using Contracts.Common;
using Contracts.Protos.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Auth.Infrastructure.Services;

public sealed class DatabaseAuditSink(IServiceScopeFactory scopes) : IAuditSink
{
    public async Task WriteAsync(AuditEntryBatch batch, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var ids = batch.Entries.Select(entry => entry.EventId).ToArray();
        // A service sends a batch again when it did not get the answer.
        var known = await context.AuditLogs.Where(log => ids.Contains(log.EventId))
            .Select(log => log.EventId).ToListAsync(cancellationToken);
        context.AuditLogs.AddRange(batch.Entries.Where(entry => !known.Contains(entry.EventId)).Select(entry => new AuditLogEntity
        {
            EventId = entry.EventId,
            ActorId = entry.ActorId > 0 ? entry.ActorId : null,
            Action = Cut(entry.Action, 100) ?? string.Empty,
            Module = Cut(entry.Module, 100) ?? string.Empty,
            EntityId = entry.EntityId > 0 ? entry.EntityId : null,
            Details = string.IsNullOrWhiteSpace(entry.Details) ? null : entry.Details,
            IpAddress = Cut(entry.IpAddress, 45),
            UserAgent = Cut(entry.UserAgent, 300),
            CreatedAt = entry.CreatedAt?.ToDateTime() ?? DateTime.UtcNow
        }));
        await context.SaveChangesAsync(cancellationToken);
    }

    private static string? Cut(string value, int length) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Length <= length ? value : value[..length];
}
