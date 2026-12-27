using Contracts.Persistence;
using Jobs.Application.Broadcasts;
using Jobs.Application.Configurations;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Jobs.Application.Workers;

public sealed class BroadcastJobProcessor(
    IJobQueue queue,
    BroadcastTemplateEngine templates,
    IEnumerable<IBroadcastChannelPublisher> publishers,
    IBroadcastNotificationSocketRegistry notifications,
    IOptions<JobsOptions> options,
    ILogger<BroadcastJobProcessor> logger)
    : ConcurencyProcess<long>(options.Value.BroadcastConcurrency, logger), IJobProcessor
{
    public JobType JobType => JobType.Broadcast;

    public Task RunAsync(CancellationToken cancellationToken) => base.ProcessAsync(cancellationToken);

    public async Task ProcessAsync(JobEntity job, CancellationToken stoppingToken)
    {
        long processed = job.Progress;
        long checkpointed = job.Progress;
        var succeeded = 0;
        var failed = 0;
        var checkpointedSucceeded = 0;
        var checkpointedFailed = 0;
        var failures = new List<BroadcastFailure>();
        CreateBroadcastJob? request = null;
        var durableResultJson = job.ResultJson;
        using var execution = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        execution.CancelAfter(TimeSpan.FromMinutes(options.Value.TimeoutMinutes));
        using var heartbeatStop = CancellationTokenSource.CreateLinkedTokenSource(execution.Token);
        var heartbeat = KeepLeaseAsync(
            job,
            () => Interlocked.Read(ref checkpointed),
            execution,
            heartbeatStop.Token);

        try
        {
            request = BroadcastJobSerializer.Parse(job);
            var checkpoint = RestoreCheckpoint(job, request);
            succeeded = checkpoint.Succeeded;
            failed = checkpoint.Failed;
            checkpointedSucceeded = succeeded;
            checkpointedFailed = failed;
            failures.AddRange(checkpoint.Failures);
            await PublishStatusAsync(
                job,
                request,
                JobStatus.Processing,
                checkpointed,
                durableResultJson,
                succeeded,
                failed,
                job.UpdatedAt,
                cancellationToken: execution.Token);
            var publisher = publishers.SingleOrDefault(candidate => candidate.Channel == request.Channel)
                ?? throw new InvalidOperationException(
                    $"No publisher is registered for broadcast channel '{request.Channel}'.");
            if (!templates.TryCompile(
                    request.SubjectTemplate,
                    request.ContentTemplate,
                    out var compiled,
                    out var templateError))
                throw new InvalidOperationException(templateError);

            foreach (var recipient in request.Recipients.Skip((int)processed))
            {
                execution.Token.ThrowIfCancellationRequested();
                try
                {
                    var rendered = await compiled.RenderAsync(request, recipient);
                    ValidateRendered(request.Channel, rendered);
                    await publisher.PublishAsync(
                        new BroadcastMessage(
                            recipient.Address,
                            recipient.DisplayName,
                            rendered.Subject,
                            rendered.Content,
                            job.Id,
                            checked((int)processed + 1)),
                        execution.Token);
                    succeeded++;
                }
                catch (OperationCanceledException) when (execution.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    failed++;
                    if (failures.Count < 100)
                        failures.Add(new BroadcastFailure(
                            recipient.Address,
                            "Publish failed."));
                    logger.LogWarning(
                        exception,
                        "Broadcast job {JobId} failed to publish for {Address}",
                        job.Id,
                        recipient.Address);
                }

                Interlocked.Increment(ref processed);
                var checkpointJson = BroadcastJobSerializer.SerializeResult(
                    new BroadcastJobResult(
                        request.Recipients.Count,
                        succeeded,
                        failed,
                        failures));
                if (!await queue.CheckpointAsync(
                        job,
                        processed,
                        checkpointJson,
                        execution.Token))
                    throw new InvalidOperationException("Broadcast job lease was lost.");
                Interlocked.Exchange(ref checkpointed, processed);
                durableResultJson = checkpointJson;
                checkpointedSucceeded = succeeded;
                checkpointedFailed = failed;
                await PublishStatusAsync(
                    job,
                    request,
                    JobStatus.Processing,
                    processed,
                    checkpointJson,
                    succeeded,
                    failed,
                    DateTime.UtcNow,
                    cancellationToken: execution.Token);
            }

            if (succeeded == 0 && failed > 0)
                throw new InvalidOperationException("Every broadcast delivery failed.");

            await heartbeatStop.CancelAsync();
            await heartbeat;
            execution.Token.ThrowIfCancellationRequested();

            var result = new BroadcastJobResult(
                request.Recipients.Count,
                succeeded,
                failed,
                failures);
            var resultJson = BroadcastJobSerializer.SerializeResult(result);
            if (!await queue.CompleteAsync(
                    job,
                    processed,
                    resultJson,
                    execution.Token))
                throw new InvalidOperationException("Broadcast job lease was lost.");

            var completedAt = DateTime.UtcNow;
            logger.LogInformation(
                "Broadcast job {JobId} completed: {Succeeded} succeeded, {Failed} failed",
                job.Id,
                succeeded,
                failed);
            await PublishStatusAsync(
                job,
                request,
                JobStatus.Completed,
                processed,
                resultJson,
                succeeded,
                failed,
                completedAt,
                completedAt: completedAt);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Broadcast job {JobId} attempt {Attempt} failed",
                job.Id,
                job.Attempts);
            var error = stoppingToken.IsCancellationRequested
                ? null
                : execution.IsCancellationRequested
                    ? "Broadcast timed out or lost its worker lease. Please try again."
                    : "Broadcast failed. Please verify the channel configuration and try again.";
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await queue.FinishAttemptAsync(job, error, cleanup.Token);
            var status = error == null ? JobStatus.Pending : JobStatus.Failed;
            var updatedAt = DateTime.UtcNow;
            await PublishStatusAsync(
                job,
                request,
                status,
                checkpointed,
                durableResultJson,
                checkpointedSucceeded,
                checkpointedFailed,
                updatedAt,
                error,
                status == JobStatus.Failed ? updatedAt : null,
                cleanup.Token);
        }
        finally
        {
            await heartbeatStop.CancelAsync();
            await heartbeat;
        }
    }

    private async Task PublishStatusAsync(
        JobEntity job,
        CreateBroadcastJob? request,
        JobStatus status,
        long progress,
        string? resultJson,
        int succeeded,
        int failed,
        DateTime updatedAt,
        string? error = null,
        DateTime? completedAt = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await notifications.PublishAsync(new BroadcastJobNotification(
                job.Id,
                job.RequestedBy,
                status,
                request?.Channel.ToString().ToLowerInvariant(),
                request?.SubjectTemplate,
                request?.Recipients.Count,
                progress,
                job.Attempts,
                error,
                resultJson,
                job.ScheduledAt,
                job.CreatedAt,
                updatedAt,
                job.StartedAt,
                completedAt,
                succeeded,
                failed), cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogDebug(exception, "Unable to publish broadcast job {JobId} status", job.Id);
        }
    }

    private async Task KeepLeaseAsync(
        JobEntity job,
        Func<long> progress,
        CancellationTokenSource execution,
        CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(
                TimeSpan.FromSeconds(options.Value.HeartbeatSeconds));
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                if (!await queue.RenewAsync(job, progress(), cancellationToken))
                {
                    await execution.CancelAsync();
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to renew broadcast job {JobId}", job.Id);
            await execution.CancelAsync();
        }
    }

    private static void ValidateRendered(
        BroadcastChannel channel,
        RenderedBroadcast rendered)
    {
        if (string.IsNullOrWhiteSpace(rendered.Subject) || rendered.Subject.Length > 998 ||
            rendered.Subject.Contains('\r') || rendered.Subject.Contains('\n'))
            throw new InvalidOperationException("Rendered broadcast subject is invalid.");
        if (string.IsNullOrWhiteSpace(rendered.Content))
            throw new InvalidOperationException("Rendered broadcast content is empty.");
        if (channel == BroadcastChannel.Telegram &&
            rendered.Subject.Trim().Length + rendered.Content.Trim().Length + 2 > 4096)
            throw new InvalidOperationException("Rendered Telegram message exceeds 4096 characters.");
    }

    private static BroadcastJobResult RestoreCheckpoint(
        JobEntity job,
        CreateBroadcastJob request)
    {
        if (job.Progress == 0)
            return new BroadcastJobResult(request.Recipients.Count, 0, 0, []);

        var checkpoint = BroadcastJobSerializer.ParseResult(job.ResultJson);
        if (job.Progress < 0 || job.Progress > request.Recipients.Count ||
            checkpoint == null || checkpoint.Total != request.Recipients.Count ||
            checkpoint.Succeeded < 0 || checkpoint.Failed < 0 ||
            checkpoint.Succeeded + checkpoint.Failed != job.Progress ||
            checkpoint.Failures is null ||
            checkpoint.Failures.Count > checkpoint.Failed)
            throw new InvalidOperationException("Broadcast checkpoint is invalid.");

        return checkpoint;
    }

    protected override async Task ReceiveMessageAsync(
        long jobId,
        CancellationToken cancellationToken)
    {
        var job = await queue.TryClaimAsync(jobId, JobType, cancellationToken);
        if (job != null)
            await ProcessAsync(job, cancellationToken);
    }

    protected override async Task<IEnumerable<long>> PrefetchMessageAsync(
        IEnumerable<long> excluded,
        CancellationToken cancellationToken) =>
        await queue.PrefetchJobIdsAsync(JobType, excluded, 10, cancellationToken);
}
