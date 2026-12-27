using System.Text;
using Contracts.Persistence;
using Jobs.Application.Configurations;
using Jobs.Application.Imports;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Jobs.Application.Workers;

public sealed class ImportJobProcessor(
    IJobQueue queue,
    IImportFileStore files,
    IImportDefinitionRegistry definitions,
    IImportBatchWriter writer,
    ImportErrorReportWriter errorReports,
    IImportNotificationSocketRegistry notifications,
    IOptions<JobsOptions> options,
    ILogger<ImportJobProcessor> logger)
    : ConcurencyProcess<long>(options.Value.ImportConcurrency, logger), IJobProcessor
{
    public JobType JobType => JobType.Import;

    public Task RunAsync(CancellationToken cancellationToken) => base.ProcessAsync(cancellationToken);

    public async Task ProcessAsync(JobEntity job, CancellationToken stoppingToken)
    {
        CreateImportJob? request = null;
        ImportCheckpoint checkpoint = ImportCheckpoint.Empty;
        using var execution = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        execution.CancelAfter(TimeSpan.FromMinutes(options.Value.ImportTimeoutMinutes));
        using var heartbeatStop = CancellationTokenSource.CreateLinkedTokenSource(execution.Token);
        var heartbeat = KeepLeaseAsync(job, () => checkpoint.RowsRead, execution, heartbeatStop.Token);
        try
        {
            request = ImportJobSerializer.Parse(job);
            checkpoint = ImportCheckpoint.Restore(job);
            var definition = definitions.Get(request.ResourceType, request.DefinitionVersion);
            if (!files.Exists(request.FileKey))
                throw new InvalidDataException("Import source file is missing.");

            await PublishAsync(job, request, JobStatus.Processing, checkpoint, cancellationToken: execution.Token);
            await using var input = files.OpenRead(request.FileKey);
            await using var rowReader = await ImportTabularReader.OpenAsync(input, request.Format, execution.Token);
            var headerIssues = ImportRowParser.ValidateHeaders(definition, rowReader.Headers);
            if (headerIssues.Count > 0)
            {
                await errorReports.WriteBatchAsync(job.Id, checkpoint.NextBatchIndex, headerIssues, execution.Token);
                checkpoint = checkpoint with
                {
                    NextBatchIndex = checkpoint.NextBatchIndex + 1,
                    Failed = checkpoint.Failed + 1
                };
                await FailTerminalAsync(job, request, checkpoint, "Import template headers are invalid.", execution.Token);
                return;
            }

            var batch = new List<ImportRawRow>(options.Value.ImportBatchRows);
            long batchBytes = 0;
            long skippedForResume = 0;
            await foreach (var row in rowReader.ReadRowsAsync(execution.Token))
            {
                if (skippedForResume < checkpoint.RowsRead)
                {
                    skippedForResume++;
                    continue;
                }

                var rowBytes = EstimateBytes(row);
                if (batch.Count > 0 && (batch.Count >= options.Value.ImportBatchRows ||
                    batchBytes + rowBytes > options.Value.ImportBatchBytes))
                {
                    checkpoint = await ProcessBatchAsync(job, request, checkpoint, batch, execution.Token);
                    batch.Clear();
                    batchBytes = 0;
                }
                batch.Add(row);
                batchBytes += rowBytes;
            }

            if (skippedForResume != checkpoint.RowsRead)
                throw new InvalidDataException("Import checkpoint exceeds the number of rows in the source file.");
            if (batch.Count > 0)
                checkpoint = await ProcessBatchAsync(job, request, checkpoint, batch, execution.Token);

            await heartbeatStop.CancelAsync();
            await heartbeat;
            execution.Token.ThrowIfCancellationRequested();
            var report = await errorReports.FinalizeAsync(
                job.Id, checkpoint.NextBatchIndex, request.ResourceType, execution.Token);
            var completed = await queue.CompleteAsync(
                job,
                checkpoint.RowsRead,
                checkpoint.Serialize(),
                execution.Token,
                report?.FileName,
                report?.FileKey,
                report?.FileSize);
            if (!completed) throw new InvalidOperationException("Import job lease was lost.");
            errorReports.DeleteParts(job.Id, checkpoint.NextBatchIndex);
            TryDelete(request.FileKey);
            await PublishAsync(job, request, JobStatus.Completed, checkpoint, report?.FileName);
        }
        catch (InvalidDataException exception)
        {
            logger.LogWarning(exception, "Import job {JobId} contains invalid data", job.Id);
            using var finalization = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            if (request != null)
                await FailTerminalAsync(job, request, checkpoint, exception.Message, finalization.Token);
            else
                await queue.FailAsync(job, checkpoint.RowsRead, checkpoint.Serialize(), exception.Message,
                    finalization.Token);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Import job {JobId} attempt {Attempt} failed", job.Id, job.Attempts);
            using var finalization = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            if (stoppingToken.IsCancellationRequested)
            {
                await queue.FinishAttemptAsync(job, null, finalization.Token);
            }
            else if (job.Attempts < options.Value.MaxAttempts)
            {
                await queue.FinishAttemptAsync(job, null, finalization.Token);
                if (request != null)
                    await PublishAsync(job, request, JobStatus.Pending, checkpoint,
                        error: "Import will be retried.", cancellationToken: finalization.Token);
            }
            else
            {
                var error = execution.IsCancellationRequested
                    ? "Import timed out or lost its worker lease."
                    : "Import failed after the retry limit was reached.";
                if (request != null)
                    await FailTerminalAsync(job, request, checkpoint, error, finalization.Token);
                else
                    await queue.FailAsync(job, checkpoint.RowsRead, checkpoint.Serialize(), error,
                        finalization.Token);
            }
        }
        finally
        {
            await heartbeatStop.CancelAsync();
            await heartbeat;
        }
    }

    private async Task<ImportCheckpoint> ProcessBatchAsync(
        JobEntity job,
        CreateImportJob request,
        ImportCheckpoint checkpoint,
        IReadOnlyList<ImportRawRow> batch,
        CancellationToken cancellationToken)
    {
        var valid = new List<ImportDataRow>(batch.Count);
        var errors = new List<ImportRowIssue>();
        var localFailed = 0;
        foreach (var raw in batch)
        {
            var parsed = ImportRowParser.Parse(request.ResourceType, raw);
            if (parsed.Row != null) valid.Add(parsed.Row);
            if (parsed.Issues.Count > 0)
            {
                localFailed++;
                errors.AddRange(parsed.Issues);
            }
        }

        var outcome = valid.Count == 0
            ? new ImportBatchOutcome(0, 0, 0, 0, [])
            : await writer.WriteAsync(
                job.Id,
                checkpoint.NextBatchIndex,
                job.RequestedBy,
                request.Mode,
                request.ResourceType,
                valid,
                cancellationToken);
        errors.AddRange(outcome.Errors);
        await errorReports.WriteBatchAsync(
            job.Id,
            checkpoint.NextBatchIndex,
            errors,
            cancellationToken);

        var next = checkpoint with
        {
            RowsRead = checkpoint.RowsRead + batch.Count,
            NextBatchIndex = checkpoint.NextBatchIndex + 1,
            Created = checkpoint.Created + outcome.Created,
            Updated = checkpoint.Updated + outcome.Updated,
            Skipped = checkpoint.Skipped + outcome.Skipped,
            Failed = checkpoint.Failed + outcome.Failed + localFailed
        };
        if (!await queue.CheckpointAsync(job, next.RowsRead, next.Serialize(), cancellationToken))
            throw new InvalidOperationException("Import job lease was lost while saving a checkpoint.");
        await PublishAsync(job, request, JobStatus.Processing, next, cancellationToken: cancellationToken);
        return next;
    }

    private async Task FailTerminalAsync(
        JobEntity job,
        CreateImportJob request,
        ImportCheckpoint checkpoint,
        string error,
        CancellationToken cancellationToken)
    {
        var report = await errorReports.FinalizeAsync(
            job.Id, checkpoint.NextBatchIndex, request.ResourceType, cancellationToken);
        var failed = await queue.FailAsync(
            job,
            checkpoint.RowsRead,
            checkpoint.Serialize(),
            error,
            cancellationToken,
            report?.FileName,
            report?.FileKey,
            report?.FileSize);
        if (!failed) return;
        errorReports.DeleteParts(job.Id, checkpoint.NextBatchIndex);
        TryDelete(request.FileKey);
        await PublishAsync(job, request, JobStatus.Failed, checkpoint, report?.FileName, error, cancellationToken);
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
            logger.LogError(exception, "Unable to renew import job {JobId}", job.Id);
            await execution.CancelAsync();
        }
    }

    private Task PublishAsync(
        JobEntity job,
        CreateImportJob request,
        JobStatus status,
        ImportCheckpoint checkpoint,
        string? fileName = null,
        string? error = null,
        CancellationToken cancellationToken = default) =>
        notifications.PublishAsync(new ImportJobNotification(
            job.Id,
            job.RequestedBy,
            status,
            request.ResourceType,
            request.Format,
            checkpoint.RowsRead,
            checkpoint.Created,
            checkpoint.Updated,
            checkpoint.Skipped,
            checkpoint.Failed,
            fileName,
            error), cancellationToken);

    private static long EstimateBytes(ImportRawRow row)
    {
        long total = 32;
        foreach (var (key, value) in row.Values)
            total += Encoding.UTF8.GetByteCount(key) + Encoding.UTF8.GetByteCount(value) + 2;
        return total;
    }

    private void TryDelete(string key)
    {
        try { files.Delete(key); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    protected override async Task ReceiveMessageAsync(long jobId, CancellationToken cancellationToken)
    {
        var job = await queue.TryClaimAsync(jobId, JobType, cancellationToken);
        if (job != null) await ProcessAsync(job, cancellationToken);
    }

    protected override async Task<IEnumerable<long>> PrefetchMessageAsync(
        IEnumerable<long> excluded,
        CancellationToken cancellationToken) =>
        await queue.PrefetchJobIdsAsync(JobType, excluded, options.Value.ImportConcurrency * 2, cancellationToken);
}
