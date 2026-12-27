using System.Net.WebSockets;
using Jobs.Domain.Entities;

namespace Jobs.Application.Interfaces;

public interface IExportNotificationSocketRegistry
{
    Task PublishAsync(
        ExportJobNotification notification,
        CancellationToken cancellationToken = default);
    Registration Register(long userId, WebSocket socket);
}

public sealed record ExportJobNotification(
    long JobId,
    long RequestedBy,
    JobStatus Status,
    string ResourceType,
    string Format,
    long Progress,
    string? FileName,
    string? Error);

public sealed class Registration : IDisposable
{
    private readonly Func<byte[], CancellationToken, Task<bool>> _send;
    private Action? _dispose;

    internal Registration(Func<byte[], CancellationToken, Task<bool>> send, Action dispose)
    {
        _send = send;
        _dispose = dispose;
    }

    public Task<bool> SendAsync(byte[] payload, CancellationToken cancellationToken = default) =>
        _send(payload, cancellationToken);
    public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
}
