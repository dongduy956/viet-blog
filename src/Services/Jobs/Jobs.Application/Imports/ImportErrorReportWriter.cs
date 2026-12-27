using System.Text;
using Jobs.Domain.Interfaces;

namespace Jobs.Application.Imports;

public sealed class ImportErrorReportWriter(IImportFileStore files)
{
    public async Task WriteBatchAsync(
        long jobId,
        int batchIndex,
        IReadOnlyList<ImportRowIssue> errors,
        CancellationToken cancellationToken)
    {
        if (errors.Count == 0) return;
        var key = PartKey(jobId, batchIndex);
        if (files.Exists(key)) return;
        var partialKey = PartialPartKey(jobId, batchIndex);
        await using (var stream = files.Create(partialKey, overwrite: true))
        await using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 65536, leaveOpen: false))
        {
            foreach (var error in errors.OrderBy(item => item.RowNumber))
            {
                cancellationToken.ThrowIfCancellationRequested();
                await writer.WriteLineAsync(string.Join(',',
                    Escape(error.RowNumber.ToString()),
                    Escape(error.Code),
                    Escape(error.Field),
                    Escape(error.Message)));
            }
            await writer.FlushAsync(cancellationToken);
        }
        if (files.Exists(key)) TryDelete(partialKey);
        else files.Move(partialKey, key);
    }

    public async Task<ImportErrorReport?> FinalizeAsync(
        long jobId,
        int batchCount,
        string resourceType,
        CancellationToken cancellationToken)
    {
        var parts = Enumerable.Range(0, batchCount)
            .Select(index => PartKey(jobId, index))
            .Where(files.Exists)
            .ToArray();
        if (parts.Length == 0) return null;

        var key = $"{jobId}.import-errors.csv";
        await using (var output = files.Create(key, overwrite: true))
        {
            var header = new UTF8Encoding(true).GetBytes("row_number,code,field,message\r\n");
            await output.WriteAsync(header, cancellationToken);
            foreach (var part in parts)
            {
                await using var input = files.OpenRead(part);
                await input.CopyToAsync(output, cancellationToken);
            }
            await output.FlushAsync(cancellationToken);
        }
        return new ImportErrorReport(
            key,
            $"{resourceType}-import-errors-{jobId}.csv",
            files.GetLength(key));
    }

    public void DeleteParts(long jobId, int batchCount)
    {
        for (var index = 0; index < batchCount; index++)
        {
            TryDelete(PartKey(jobId, index));
            TryDelete(PartialPartKey(jobId, index));
        }
    }

    private static string PartKey(long jobId, int batchIndex) =>
        $"{jobId}-{batchIndex}.import-errors.part";

    private static string PartialPartKey(long jobId, int batchIndex) =>
        $"{PartKey(jobId, batchIndex)}.partial";

    private static string Escape(string value) =>
        value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;

    private void TryDelete(string key)
    {
        try { files.Delete(key); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

public sealed record ImportErrorReport(string FileKey, string FileName, long FileSize);
