using Contracts.Persistence;

namespace Contracts.Interfaces;

public interface IImportBatchReceiptRepository
{
    Task<ImportBatchReceiptEntity?> FindAsync(
        long jobId,
        int batchIndex,
        string resourceType,
        CancellationToken cancellationToken = default);
    Task AddAsync(
        ImportBatchReceiptEntity receipt,
        CancellationToken cancellationToken = default);
}
