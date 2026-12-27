using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
using Jobs.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace Jobs.Application.Services;

public sealed class ExportNotificationSocketRegistry(ILogger<ExportNotificationSocketRegistry> logger)
    : IExportNotificationSocketRegistry
{
    private readonly ConcurrentDictionary<long, ConcurrentDictionary<Guid, Connection>> _connections = [];

    public Registration Register(long userId, WebSocket socket)
    {
        var id = Guid.NewGuid();
        var connection = new Connection(socket);
        _connections.GetOrAdd(userId, _ => [])[id] = connection;
        return new Registration(connection.SendAsync, () => Remove(userId, id));
    }

    public async Task PublishAsync(
        ExportJobNotification notification,
        CancellationToken cancellationToken = default)
    {
        if (!_connections.TryGetValue(notification.RequestedBy, out var connections)) return;
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            type = "export-job-changed",
            jobId = notification.JobId.ToString(),
            status = notification.Status.ToString(),
            resourceType = notification.ResourceType,
            format = notification.Format,
            progress = notification.Progress,
            fileName = notification.FileName ?? "",
            error = notification.Error ?? ""
        });
        await Task.WhenAll(connections.Select(pair =>
            PublishToConnectionAsync(notification.RequestedBy, pair.Key, pair.Value, payload, cancellationToken)));
    }

    private async Task PublishToConnectionAsync(
        long userId, Guid connectionId, Connection connection, byte[] payload, CancellationToken cancellationToken)
    {
        try
        {
            if (!await connection.SendAsync(payload, cancellationToken)) Remove(userId, connectionId);
        }
        catch (Exception exception)
        {
            Remove(userId, connectionId);
            logger.LogDebug(exception, "Unable to send export notification to user {UserId}", userId);
        }
    }

    private void Remove(long userId, Guid id)
    {
        if (!_connections.TryGetValue(userId, out var connections)) return;
        connections.TryRemove(id, out _);
        if (connections.IsEmpty) _connections.TryRemove(userId, out _);
    }

    private sealed class Connection(WebSocket socket)
    {
        private readonly SemaphoreSlim _sendLock = new(1, 1);

        public async Task<bool> SendAsync(byte[] payload, CancellationToken cancellationToken)
        {
            if (socket.State != WebSocketState.Open) return false;
            var lockTaken = false;
            try
            {
                await _sendLock.WaitAsync(cancellationToken);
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
                if (lockTaken) _sendLock.Release();
            }
        }
    }

}
