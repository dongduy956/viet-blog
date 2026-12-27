using System.Collections.Concurrent;
using System.Net.WebSockets;
using Jobs.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace Jobs.Application.Services;

public sealed class BroadcastNotificationSocketRegistry(
    ILogger<BroadcastNotificationSocketRegistry> logger)
    : IBroadcastNotificationSocketRegistry
{
    private readonly ConcurrentDictionary<Guid, Connection> _connections = [];

    public BroadcastSocketRegistration Register(WebSocket socket)
    {
        var id = Guid.NewGuid();
        var connection = new Connection(socket);
        _connections[id] = connection;
        return new BroadcastSocketRegistration(
            connection.SendAsync,
            connection.Watch,
            () => _connections.TryRemove(id, out _));
    }

    public async Task PublishAsync(
        BroadcastJobNotification notification,
        CancellationToken cancellationToken = default)
    {
        var payload = notification.Serialize();
        await Task.WhenAll(_connections
            .Where(pair => pair.Value.IsWatching(notification.JobId))
            .Select(pair => PublishToConnectionAsync(
                pair.Key,
                pair.Value,
                payload,
                notification.JobId,
                cancellationToken)));
    }

    private async Task PublishToConnectionAsync(
        Guid connectionId,
        Connection connection,
        byte[] payload,
        long jobId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await connection.SendAsync(payload, cancellationToken))
                _connections.TryRemove(connectionId, out _);
        }
        catch (Exception exception)
        {
            _connections.TryRemove(connectionId, out _);
            logger.LogDebug(exception, "Unable to send broadcast job {JobId} notification", jobId);
        }
    }

    private sealed class Connection(WebSocket socket)
    {
        private readonly Lock _watchLock = new();
        private readonly SemaphoreSlim _sendLock = new(1, 1);
        private HashSet<long> _watchedJobIds = [];

        public void Watch(IReadOnlyCollection<long> jobIds)
        {
            lock (_watchLock)
                _watchedJobIds = jobIds.ToHashSet();
        }

        public bool IsWatching(long jobId)
        {
            lock (_watchLock)
                return _watchedJobIds.Contains(jobId);
        }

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
