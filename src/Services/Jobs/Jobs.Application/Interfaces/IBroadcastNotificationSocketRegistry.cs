using System.Net.WebSockets;
using System.Text.Json;
using Jobs.Domain.Entities;

namespace Jobs.Application.Interfaces;

public interface IBroadcastNotificationSocketRegistry
{
    Task PublishAsync(
        BroadcastJobNotification notification,
        CancellationToken cancellationToken = default);
    BroadcastSocketRegistration Register(WebSocket socket);
}

public sealed record BroadcastJobNotification(
    long JobId,
    long RequestedBy,
    JobStatus Status,
    string? Channel,
    string? Subject,
    int? RecipientCount,
    long RowsWritten,
    int Attempts,
    string? Error,
    string? ResultJson,
    DateTime? ScheduledAt,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    int Succeeded,
    int Failed)
{
    public byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(new
    {
        type = "broadcast-job-changed",
        jobId = JobId.ToString(),
        requestedBy = RequestedBy,
        status = Status.ToString(),
        channel = Channel ?? string.Empty,
        subject = Subject ?? string.Empty,
        recipientCount = RecipientCount,
        rowsWritten = RowsWritten,
        attempts = Attempts,
        error = Error ?? string.Empty,
        resultJson = ResultJson ?? string.Empty,
        scheduledAt = ScheduledAt,
        createdAt = CreatedAt,
        updatedAt = UpdatedAt,
        startedAt = StartedAt,
        completedAt = CompletedAt,
        succeeded = Succeeded,
        failed = Failed
    });
}

public sealed class BroadcastSocketRegistration : IDisposable
{
    private readonly Func<byte[], CancellationToken, Task<bool>> _send;
    private readonly Action<IReadOnlyCollection<long>> _watch;
    private Action? _dispose;

    internal BroadcastSocketRegistration(
        Func<byte[], CancellationToken, Task<bool>> send,
        Action<IReadOnlyCollection<long>> watch,
        Action dispose)
    {
        _send = send;
        _watch = watch;
        _dispose = dispose;
    }

    public Task<bool> SendAsync(byte[] payload, CancellationToken cancellationToken = default) =>
        _send(payload, cancellationToken);

    public void Watch(IReadOnlyCollection<long> jobIds) => _watch(jobIds);

    public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
}
