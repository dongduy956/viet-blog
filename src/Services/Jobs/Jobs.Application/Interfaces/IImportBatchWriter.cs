using Jobs.Application.Imports;

namespace Jobs.Application.Interfaces;

public interface IImportBatchWriter
{
    Task<ImportBatchOutcome> WriteAsync(
        long jobId,
        int batchIndex,
        long requestedBy,
        ImportMode mode,
        string resourceType,
        IReadOnlyList<ImportDataRow> rows,
        CancellationToken cancellationToken = default);
}

public sealed record ImportBatchOutcome(
    int Created,
    int Updated,
    int Skipped,
    int Failed,
    IReadOnlyList<ImportRowIssue> Errors);
