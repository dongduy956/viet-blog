using System.Globalization;
using System.Text.Json;
using Contracts.Common;
using Contracts.Protos.Auth;
using Contracts.Results;
using Google.Protobuf.WellKnownTypes;
using Jobs.Application.Interfaces;
using Microsoft.AspNetCore.Http.Features;

namespace Jobs.Grpc.Services;

public static class ImportEndpoints
{
    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/imports")
            .RequireAuthorization(JobGrpcServiceImpl.ExportPolicy);

        group.MapPost("/uploads", async (
            ImportUploadCreation request,
            IImportUploadService uploads,
            CancellationToken cancellationToken) =>
            ToResult(await uploads.CreateAsync(request, cancellationToken)));

        group.MapGet("/uploads/{id:long}", async (
            long id,
            IImportUploadService uploads,
            CancellationToken cancellationToken) =>
            ToResult(await uploads.GetAsync(id, cancellationToken)));

        group.MapPut("/uploads/{id:long}", async (
            long id,
            HttpContext context,
            IImportUploadService uploads) =>
        {
            var sizeFeature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (sizeFeature is { IsReadOnly: false }) sizeFeature.MaxRequestBodySize = null;
            if (!TryGetUploadOffset(context.Request, out var offset))
                return ToResult(ServiceResult<ImportUploadModel>.Failure(
                    ServiceError.Validation(
                        "Upload-Offset must be a non-negative integer.",
                        "Upload-Offset",
                        "invalid_upload_offset")));
            return ToResult(await uploads.UploadAsync(
                id,
                offset,
                context.Request.Body,
                context.Request.ContentLength,
                context.RequestAborted));
        });

        group.MapPost("/uploads/{id:long}/seal", async (
            long id,
            IImportUploadService uploads,
            CancellationToken cancellationToken) =>
            ToResult(await uploads.SealAsync(id, cancellationToken)));

        group.MapPost("/jobs", async (
            ImportJobCreation request,
            HttpContext context,
            IImportJobService jobs,
            IAuditTrail audit,
            ICurrentUser user,
            CancellationToken cancellationToken) =>
        {
            var result = await jobs.CreateAsync(request, cancellationToken);
            if (result.IsSuccess)
                audit.Record(new AuditEntry
                {
                    EventId = Guid.NewGuid().ToString("N"),
                    ActorId = user.UserId,
                    Action = "CreateImport",
                    Module = "imports",
                    Details = JsonSerializer.Serialize(request, JsonSerializerOptions.Web),
                    UserAgent = context.Request.Headers.UserAgent.ToString(),
                    CreatedAt = Timestamp.FromDateTime(DateTime.UtcNow)
                });
            return ToResult(result);
        });

        group.MapGet("/templates/{resourceType}", async (
            string resourceType,
            string? format,
            IImportJobService jobs,
            CancellationToken cancellationToken) =>
            ToDownload(await jobs.DownloadTemplateAsync(
                resourceType,
                format ?? "csv",
                cancellationToken)));

        group.MapGet("/jobs/{id:long}/errors", async (
            long id,
            IImportJobService jobs,
            CancellationToken cancellationToken) =>
            ToDownload(await jobs.DownloadErrorsAsync(id, cancellationToken)));

        return endpoints;
    }

    private static bool TryGetUploadOffset(HttpRequest request, out long offset)
    {
        if (!request.Headers.TryGetValue("Upload-Offset", out var values) || values.Count != 1)
        {
            offset = 0;
            return false;
        }
        var value = values[0];
        if (string.IsNullOrWhiteSpace(value))
        {
            offset = 0;
            return false;
        }
        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out offset) && offset >= 0;
    }

    private static IResult ToResult<T>(ServiceResult<T> result) =>
        Results.Json(result, statusCode: result.IsSuccess
            ? StatusCodes.Status200OK
            : result.Errors.Max(error => error.StatusCode));

    private static IResult ToDownload(ServiceResult<ImportDownload> result)
    {
        if (!result.IsSuccess) return ToResult(result);
        var download = result.Value!;
        return Results.Stream(
            download.Content,
            download.ContentType,
            download.FileName,
            enableRangeProcessing: false);
    }
}
