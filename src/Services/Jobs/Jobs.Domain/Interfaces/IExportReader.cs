using Jobs.Domain.Entities;

namespace Jobs.Domain.Interfaces;

public interface IExportReader
{
    ExportReadResult Read(JobEntity job, CancellationToken cancellationToken);
}

public sealed record ExportReadResult(
    IReadOnlyList<string> Headers,
    IAsyncEnumerable<IReadOnlyList<string?>> Rows);
