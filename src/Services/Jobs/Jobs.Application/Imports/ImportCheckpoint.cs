using System.Text.Json;
using Jobs.Domain.Entities;

namespace Jobs.Application.Imports;

public sealed record ImportCheckpoint(
    long RowsRead,
    int NextBatchIndex,
    long Created,
    long Updated,
    long Skipped,
    long Failed)
{
    public static ImportCheckpoint Empty { get; } = new(0, 0, 0, 0, 0, 0);

    public static ImportCheckpoint Restore(JobEntity job)
    {
        if (string.IsNullOrWhiteSpace(job.ResultJson)) return Empty;
        var checkpoint = JsonSerializer.Deserialize<ImportCheckpoint>(job.ResultJson)
            ?? throw new InvalidDataException("Import checkpoint is invalid.");
        if (checkpoint.RowsRead < 0 || checkpoint.NextBatchIndex < 0 || checkpoint.Created < 0 ||
            checkpoint.Updated < 0 || checkpoint.Skipped < 0 || checkpoint.Failed < 0 ||
            checkpoint.RowsRead != job.Progress)
            throw new InvalidDataException("Import checkpoint is invalid.");
        return checkpoint;
    }

    public string Serialize() => JsonSerializer.Serialize(this);
}
