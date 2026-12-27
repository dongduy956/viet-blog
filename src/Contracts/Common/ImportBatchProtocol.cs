using System.Security.Cryptography;
using System.Text;
using Contracts.Configurations;
using Contracts.Interfaces;
using Contracts.Persistence;
using Contracts.Protos.Common;
using Contracts.Protos.Imports;
using Google.Protobuf;
using Grpc.Core;

namespace Contracts.Common;

public static class ImportBatchProtocol
{
    public static bool IsServiceAuthorized(Metadata headers, string expectedKey)
    {
        var suppliedKey = headers.GetValue(ExportSourceOptions.KeyHeader) ?? string.Empty;
        if (expectedKey.Length < 32 || suppliedKey.Length != expectedKey.Length) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expectedKey),
            Encoding.UTF8.GetBytes(suppliedKey));
    }

    private static string ComputeHash(IMessage request) =>
        Convert.ToHexString(SHA256.HashData(request.ToByteArray()));

    private static async Task<ImportBatchResult?> TryReplayAsync(
        IImportBatchReceiptRepository receipts,
        ImportBatchContext context,
        string resourceType,
        string requestHash,
        CancellationToken cancellationToken)
    {
        var receipt = await receipts.FindAsync(
            context.JobId,
            context.BatchIndex,
            resourceType,
            cancellationToken);
        if (receipt == null) return null;
        if (!string.Equals(receipt.RequestHash, requestHash, StringComparison.Ordinal))
            return Failure(context, "import_batch_conflict", "Batch identity was reused with different content.");

        var replay = JsonParser.Default.Parse<ImportBatchResult>(receipt.ResultJson);
        replay.Replayed = true;
        return replay;
    }

    public static async Task<ImportBatchResult> ExecuteAsync(
        IMessage request,
        ImportBatchContext? context,
        string resourceType,
        int rowCount,
        IUnitOfWork unitOfWork,
        IImportBatchReceiptRepository receipts,
        Func<ImportBatchResult, CancellationToken, Task> process,
        CancellationToken cancellationToken)
    {
        if (context == null || context.JobId <= 0 || context.BatchIndex < 0 ||
            context.Mode != "continue" || rowCount is < 1 or > 500)
            return Failure(context, "invalid_import_batch", "Import batch metadata is invalid.", 400);

        var requestHash = ComputeHash(request);
        var replay = await TryReplayAsync(
            receipts,
            context,
            resourceType,
            requestHash,
            cancellationToken);
        if (replay != null) return replay;

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = Success(context);
            await process(result, cancellationToken);
            await receipts.AddAsync(
                CreateReceipt(context, resourceType, requestHash, result),
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return result;
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }

    private static ImportBatchReceiptEntity CreateReceipt(
        ImportBatchContext context,
        string resourceType,
        string requestHash,
        ImportBatchResult result) =>
        new()
        {
            JobId = context.JobId,
            BatchIndex = context.BatchIndex,
            ResourceType = resourceType,
            RequestHash = requestHash,
            ResultJson = JsonFormatter.Default.Format(result),
            CreatedAt = DateTime.UtcNow
        };

    private static ImportBatchResult Success(ImportBatchContext context) => new()
    {
        JobId = context.JobId,
        BatchIndex = context.BatchIndex,
        Result = new ResponseResult { Success = true, StatusCode = 200 }
    };

    public static ImportBatchResult Unauthorized(ImportBatchContext? context) =>
        Failure(context, "import_auth_required", "Import service authentication required.", 401);

    private static ImportBatchResult Failure(
        ImportBatchContext? context,
        string code,
        string message,
        int statusCode = 409)
    {
        var result = new ImportBatchResult
        {
            JobId = context?.JobId ?? 0,
            BatchIndex = context?.BatchIndex ?? 0,
            Result = new ResponseResult { Success = false, StatusCode = statusCode }
        };
        result.Result.Errors.Add(new ResponseError { Code = code, Message = message });
        return result;
    }

    public static void AddError(
        ImportBatchResult result,
        long rowNumber,
        string code,
        string field,
        string message)
    {
        result.Failed++;
        result.Errors.Add(new ImportRowError
        {
            RowNumber = rowNumber,
            Code = code,
            Field = field,
            Message = message
        });
    }

    public static bool ValidateRequired(
        ImportBatchResult result,
        long rowNumber,
        string field,
        string value,
        int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            AddError(result, rowNumber, "required", field, $"{field} is required.");
            return true;
        }
        if (value.Length <= maxLength) return false;
        AddError(result, rowNumber, "max_length", field,
            $"{field} must not exceed {maxLength} characters.");
        return true;
    }
}
