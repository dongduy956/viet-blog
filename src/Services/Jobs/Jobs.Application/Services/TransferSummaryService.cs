using System.Text.Json;
using Contracts.Common;
using Contracts.Protos.Jobs;
using Contracts.Results;
using Jobs.Application.Configurations;
using Jobs.Application.Exports;
using Jobs.Application.Imports;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Jobs.Application.Services;

/// <summary>State of the imports and exports of every person, without file names or who started them.</summary>
public sealed class TransferSummaryService(
    IJobsUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IOptions<JobsOptions> options)
{
    public async Task<ServiceResult<TransferSummary>> GetAsync(
        TransferSummaryQuery request,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("settings:1"))
            return ServiceResult<TransferSummary>.Failure(ServiceError.Forbidden());

        var jobs = unitOfWork.Jobs.Query().AsNoTracking()
            .Where(job => job.JobType == JobType.Import || job.JobType == JobType.Export);
        var counts = await jobs.GroupBy(job => job.Status)
            .Select(group => new { Status = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.Status, item => item.Count, cancellationToken);
        var importResults = await jobs
            .Where(job => job.JobType == JobType.Import && job.Status == JobStatus.Completed && job.ResultJson != null)
            .Select(job => job.ResultJson!)
            .ToListAsync(cancellationToken);
        var failedJobs = await jobs.Where(job => job.Status == JobStatus.Failed)
            .OrderByDescending(job => job.CreatedAt).ThenByDescending(job => job.Id)
            .Take(Math.Clamp(request.ProblemLimit > 0 ? request.ProblemLimit : 10, 1, 50))
            .ToListAsync(cancellationToken);

        var summary = new TransferSummary
        {
            Waiting = counts.GetValueOrDefault(JobStatus.Pending),
            Running = counts.GetValueOrDefault(JobStatus.Processing),
            Completed = counts.GetValueOrDefault(JobStatus.Completed),
            Failed = counts.GetValueOrDefault(JobStatus.Failed),
            WithRowErrors = importResults.LongCount(HasRowErrors),
            RetentionHours = options.Value.CleanupEnabled ? options.Value.CleanupRetentionHours : 0
        };
        summary.Problems.AddRange(failedJobs.Select(job => new TransferProblem
        {
            Id = job.Id.ToString(),
            JobType = job.JobType.ToString(),
            ResourceType = ResourceOf(job),
            Error = job.Error ?? string.Empty,
            CreatedAt = job.CreatedAt.ToString("O")
        }));
        return ServiceResult<TransferSummary>.Success(summary);
    }

    private static bool HasRowErrors(string resultJson)
    {
        try
        {
            return JsonSerializer.Deserialize<ImportCheckpoint>(resultJson)?.Failed > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    // One damaged job must not hide the whole report.
    private static string ResourceOf(JobEntity job)
    {
        try
        {
            return job.JobType == JobType.Export
                ? ExportJobSerializer.Parse(job).ResourceType
                : ImportJobSerializer.Parse(job).ResourceType;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return string.Empty;
        }
    }
}
