using System.Net.WebSockets;
using Jobs.Domain.Entities;

namespace Jobs.Application.Interfaces;

public interface IImportNotificationSocketRegistry
{
    Task PublishAsync(
        ImportJobNotification notification,
        CancellationToken cancellationToken = default);
    Registration Register(long userId, WebSocket socket);
}

public sealed record ImportJobNotification(
    long JobId,
    long RequestedBy,
    JobStatus Status,
    string ResourceType,
    string Format,
    long Progress,
    long Created,
    long Updated,
    long Skipped,
    long Failed,
    string? ErrorFileName,
    string? Error);
