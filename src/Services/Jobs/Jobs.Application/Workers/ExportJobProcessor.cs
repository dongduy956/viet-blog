using Contracts.Persistence;
using Jobs.Application.Configurations;
using Jobs.Application.Exports;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Jobs.Application.Workers;

public sealed class ExportJobProcessor(
    IJobQueue queue,
    IExportReader reader,
    IExportFileStore files,
    IExportNotificationSocketRegistry notifications,
    IOptions<JobsOptions> options,
    ILogger<ExportJobProcessor> logger)
    : ConcurencyProcess<long>(options.Value.ExportConcurrency, logger), IJobProcessor
{
    public JobType JobType => JobType.Export;

    public Task RunAsync(CancellationToken cancellationToken) => base.ProcessAsync(cancellationToken);

    public async Task ProcessAsync(JobEntity job, CancellationToken stoppingToken)
    {
        CreateExportJob? request = null;
        string? format = null;
        string? fileKey = null;
        string? partialKey = null;
        var published = false;
        var completionUncertain = false;
        long rowsWritten = 0;
        using var execution = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        execution.CancelAfter(TimeSpan.FromMinutes(options.Value.TimeoutMinutes));
        using var heartbeatStop = CancellationTokenSource.CreateLinkedTokenSource(execution.Token);
        var heartbeat = KeepLeaseAsync(job, () => Interlocked.Read(ref rowsWritten), execution, heartbeatStop.Token);
        try
        {
            request = ExportJobSerializer.Parse(job);
            await PublishStatusAsync(job, request, JobStatus.Processing, cancellationToken: execution.Token);
            format = NormalizeFormat(request.Format);
            var leaseKey = job.LeaseId?.ToString("N")
                ?? throw new InvalidOperationException("Job lease is missing.");
            fileKey = $"{job.Id}-{leaseKey}.{format}";
            partialKey = fileKey + ".partial";
            var export = reader.Read(job, execution.Token);
            await using (var output = files.Create(partialKey))
            {
                if (format == "xlsx")
                    await ExcelStreamWriter.WriteAsync(output, export.Headers, export.Rows,
                        count => Interlocked.Exchange(ref rowsWritten, count), execution.Token);
                else
                    await CsvStreamWriter.WriteAsync(output, export.Headers, export.Rows,
                        count => Interlocked.Exchange(ref rowsWritten, count), execution.Token);
            }

            await heartbeatStop.CancelAsync();
            await heartbeat;
            execution.Token.ThrowIfCancellationRequested();
            files.Move(partialKey, fileKey);
            completionUncertain = true;
            var fileName = $"{request.ResourceType}-{job.Id}.{format}";
            var fileSize = files.GetLength(fileKey);
            published = await queue.CompleteAsync(
                job, rowsWritten, null, execution.Token, fileName, fileKey, fileSize);
            completionUncertain = false;
            if (!published) throw new InvalidOperationException("Export job lease was lost.");
            job.Progress = rowsWritten;
            job.FileName = fileName;
            logger.LogInformation("Export job {JobId} completed with {Rows} rows", job.Id, rowsWritten);
            await PublishStatusAsync(job, request, JobStatus.Completed);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Export job {JobId} attempt {Attempt} failed", job.Id, job.Attempts);
            var error = stoppingToken.IsCancellationRequested ? null :
                execution.IsCancellationRequested ? "Export timed out or lost its worker lease. Please try again." :
                "Export failed. Please try again or contact an administrator with the job ID.";
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await queue.FinishAttemptAsync(job, error, cleanup.Token);
            if (error != null)
                await PublishStatusAsync(job, request, JobStatus.Failed, error, cleanup.Token);
        }
        finally
        {
            await heartbeatStop.CancelAsync();
            await heartbeat;
            if (partialKey != null) TryDelete(partialKey);
            if (!published && !completionUncertain && fileKey != null) TryDelete(fileKey);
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
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.HeartbeatSeconds));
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
            logger.LogError(exception, "Unable to renew export job {JobId}", job.Id);
            await execution.CancelAsync();
        }
    }

    private void TryDelete(string key)
    {
        try { files.Delete(key); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Unable to clean export file {FileKey}", key);
        }
    }

    private async Task PublishStatusAsync(
        JobEntity job,
        CreateExportJob? request,
        JobStatus status,
        string? error = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await notifications.PublishAsync(new ExportJobNotification(
                job.Id,
                job.RequestedBy,
                status,
                request?.ResourceType ?? string.Empty,
                request?.Format ?? string.Empty,
                job.Progress,
                job.FileName,
                error ?? job.Error), cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Unable to notify user about export job {JobId} status {Status}",
                job.Id, status);
        }
    }

    private static string NormalizeFormat(string format) => format.Trim().ToLowerInvariant() switch
    {
        "csv" => "csv",
        "xlsx" => "xlsx",
        _ => throw new InvalidOperationException("Unsupported export format.")
    };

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
