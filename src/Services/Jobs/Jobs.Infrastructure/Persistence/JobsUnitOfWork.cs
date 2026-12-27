using Contracts.Persistence;
using Jobs.Domain.Interfaces;

namespace Jobs.Infrastructure.Persistence;

public sealed class JobsUnitOfWork : UnitOfWork<JobsDbContext>, IJobsUnitOfWork
{
    public JobsUnitOfWork(
        JobsDbContext context,
        IExportJobRepository jobs,
        IImportUploadRepository importUploads)
        : base(context)
    {
        Jobs = jobs;
        ImportUploads = importUploads;
    }

    public IExportJobRepository Jobs { get; }
    public IImportUploadRepository ImportUploads { get; }
}
