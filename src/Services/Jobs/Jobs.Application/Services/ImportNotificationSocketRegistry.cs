using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
using Jobs.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace Jobs.Application.Services;

public sealed class ImportNotificationSocketRegistry(ILogger<ImportNotificationSocketRegistry> logger)
    : IImportNotificationSocketRegistry
{
    private readonly ConcurrentDictionary<long, ConcurrentDictionary<Guid, Connection>> connections = [];

    public Registration Register(long userId, WebSocket socket)
    {
        var id = Guid.NewGuid();
        var connection = new Connection(socket);
        connections.GetOrAdd(userId, _ => [])[id] = connection;
        return new Registration(connection.SendAsync, () => Remove(userId, id));
    }

    public async Task PublishAsync(
        ImportJobNotification notification,
        CancellationToken cancellationToken = default)
    {
        if (!connections.TryGetValue(notification.RequestedBy, out var userConnections)) return;
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            type = "import-job-changed",
            jobId = notification.JobId.ToString(),
            status = notification.Status.ToString(),
            resourceType = notification.ResourceType,
            format = notification.Format,
            progress = notification.Progress,
            created = notification.Created,
            updated = notification.Updated,
            skipped = notification.Skipped,
            failed = notification.Failed,
            errorFileName = notification.ErrorFileName ?? string.Empty,
            error = notification.Error ?? string.Empty
        });
        await Task.WhenAll(userConnections.Select(pair =>
            PublishAsync(notification.RequestedBy, pair.Key, pair.Value, payload, cancellationToken)));
    }

    private async Task PublishAsync(
        long userId,
        Guid connectionId,
        Connection connection,
        byte[] payload,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await connection.SendAsync(payload, cancellationToken)) Remove(userId, connectionId);
        }
        catch (Exception exception)
        {
            Remove(userId, connectionId);
            logger.LogDebug(exception, "Unable to send import notification to user {UserId}", userId);
        }
    }

    private void Remove(long userId, Guid id)
    {
        if (!connections.TryGetValue(userId, out var userConnections)) return;
        userConnections.TryRemove(id, out _);
        if (userConnections.IsEmpty) connections.TryRemove(userId, out _);
    }

    private sealed class Connection(WebSocket socket)
    {
        private readonly SemaphoreSlim sendLock = new(1, 1);

        public async Task<bool> SendAsync(byte[] payload, CancellationToken cancellationToken)
        {
            if (socket.State != WebSocketState.Open) return false;
            var lockTaken = false;
            try
            {
                await sendLock.WaitAsync(cancellationToken);
                lockTaken = true;
                if (socket.State != WebSocketState.Open) return false;
                await socket.SendAsync(payload, WebSocketMessageType.Text, true, cancellationToken);
                return true;
            }
            catch (Exception exception) when (exception is WebSocketException or OperationCanceledException or
                                               ObjectDisposedException or InvalidOperationException)
            {
                return false;
            }
            finally
            {
                if (lockTaken) sendLock.Release();
            }
        }
    }
}
