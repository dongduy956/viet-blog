using System.Text.Json;
using Jobs.Domain.Entities;

namespace Jobs.Application.Imports;

public enum ImportMode
{
    Continue
}

public sealed record CreateImportJob(
    long UploadId,
    string ResourceType,
    string Format,
    ImportMode Mode,
    int DefinitionVersion,
    string FileKey,
    string OriginalFileName,
    long FileSize,
    string Sha256);

public static class ImportJobSerializer
{
    public static CreateImportJob Parse(JobEntity job) =>
        job.JobType == JobType.Import
            ? JsonSerializer.Deserialize<CreateImportJob>(job.RequestJson)
                ?? throw new InvalidOperationException("Missing import job request.")
            : throw new InvalidOperationException("Job is not an import job.");

    public static string ModeValue(ImportMode mode) => mode == ImportMode.Continue
        ? "continue"
        : throw new InvalidOperationException("Unsupported import mode.");

}
