using Contracts.Interfaces;

namespace Jobs.Domain.Interfaces;

public interface IJobsUnitOfWork : IUnitOfWork
{
    IExportJobRepository Jobs { get; }
    IImportUploadRepository ImportUploads { get; }
}
