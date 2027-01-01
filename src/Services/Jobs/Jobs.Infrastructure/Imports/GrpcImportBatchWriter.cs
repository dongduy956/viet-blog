using Contracts.Configurations;
using Contracts.Protos.Imports;
using Jobs.Application.Imports;
using Jobs.Application.Interfaces;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Jobs.Infrastructure.Imports;

public sealed class GrpcImportBatchWriter(
    ImportGrpcChannels channels,
    IOptions<ExportSourceOptions> sourceOptions) : IImportBatchWriter
{
    private readonly AuthImportGrpcService.AuthImportGrpcServiceClient auth = new(channels.Auth);
    private readonly PostImportGrpcService.PostImportGrpcServiceClient post = new(channels.Post);

    public Task<ImportBatchOutcome> WriteAsync(
        long jobId,
        int batchIndex,
        long requestedBy,
        ImportMode mode,
        string resourceType,
        IReadOnlyList<ImportDataRow> rows,
        CancellationToken cancellationToken = default)
    {
        var context = new ImportBatchContext
        {
            JobId = jobId,
            BatchIndex = batchIndex,
            Mode = ImportJobSerializer.ModeValue(mode),
            RequestedBy = requestedBy
        };
        return resourceType switch
        {
            "roles" => WriteRolesAsync(context, rows.Cast<RoleImportDataRow>(), cancellationToken),
            "users" => WriteUsersAsync(context, rows.Cast<UserImportDataRow>(), cancellationToken),
            "categories" => WriteCategoriesAsync(context, rows.Cast<CategoryImportDataRow>(), cancellationToken),
            "series" => WriteSeriesAsync(context, rows.Cast<SeriesImportDataRow>(), cancellationToken),
            "tags" => WriteTagsAsync(context, rows.Cast<TagImportDataRow>(), cancellationToken),
            "posts" => WritePostsAsync(context, rows.Cast<PostImportDataRow>().ToArray(), cancellationToken),
            _ => throw new InvalidOperationException($"Unsupported import resource '{resourceType}'.")
        };
    }

    private async Task<ImportBatchOutcome> WriteRolesAsync(
        ImportBatchContext context,
        IEnumerable<RoleImportDataRow> rows,
        CancellationToken cancellationToken)
    {
        var request = new RoleImportBatch { Context = context };
        foreach (var row in rows)
        {
            var message = new RoleImportRow
            {
                RowNumber = row.RowNumber,
                Code = row.Code,
                Name = row.Name,
                Description = row.Description
            };
            if (row.IsActive.HasValue) message.IsActive = row.IsActive.Value;
            request.Rows.Add(message);
        }
        return ToOutcome(await auth.ImportRolesAsync(request, Headers(), cancellationToken: cancellationToken));
    }

    private async Task<ImportBatchOutcome> WriteUsersAsync(
        ImportBatchContext context,
        IEnumerable<UserImportDataRow> rows,
        CancellationToken cancellationToken)
    {
        var request = new UserImportBatch { Context = context };
        foreach (var row in rows)
        {
            var message = new UserImportRow
            {
                RowNumber = row.RowNumber,
                Email = row.Email,
                Username = row.Username,
                DisplayName = row.DisplayName,
                Password = row.Password,
                Bio = row.Bio
            };
            if (row.IsActive.HasValue) message.IsActive = row.IsActive.Value;
            message.RoleCodes.AddRange(row.RoleCodes);
            request.Rows.Add(message);
        }
        return ToOutcome(await auth.ImportUsersAsync(request, Headers(), cancellationToken: cancellationToken));
    }

    private async Task<ImportBatchOutcome> WriteCategoriesAsync(
        ImportBatchContext context,
        IEnumerable<CategoryImportDataRow> rows,
        CancellationToken cancellationToken)
    {
        var request = new CategoryImportBatch { Context = context };
        foreach (var row in rows)
        {
            var message = new CategoryImportRow
            {
                RowNumber = row.RowNumber,
                Name = row.Name,
                Slug = row.Slug,
                Description = row.Description,
                ParentSlug = row.ParentSlug
            };
            if (row.SortOrder.HasValue) message.SortOrder = row.SortOrder.Value;
            if (row.IsActive.HasValue) message.IsActive = row.IsActive.Value;
            request.Rows.Add(message);
        }
        return ToOutcome(await post.ImportCategoriesAsync(request, Headers(), cancellationToken: cancellationToken));
    }

    private async Task<ImportBatchOutcome> WriteSeriesAsync(
        ImportBatchContext context,
        IEnumerable<SeriesImportDataRow> rows,
        CancellationToken cancellationToken)
    {
        var request = new SeriesImportBatch { Context = context };
        foreach (var row in rows)
        {
            var message = new SeriesImportRow
            {
                RowNumber = row.RowNumber,
                Title = row.Title,
                Slug = row.Slug,
                Description = row.Description
            };
            if (row.CoverMediaId.HasValue) message.CoverMediaId = row.CoverMediaId.Value;
            if (row.IsActive.HasValue) message.IsActive = row.IsActive.Value;
            request.Rows.Add(message);
        }
        return ToOutcome(await post.ImportSeriesAsync(request, Headers(), cancellationToken: cancellationToken));
    }

    private async Task<ImportBatchOutcome> WriteTagsAsync(
        ImportBatchContext context,
        IEnumerable<TagImportDataRow> rows,
        CancellationToken cancellationToken)
    {
        var request = new TagImportBatch { Context = context };
        foreach (var row in rows)
        {
            var message = new TagImportRow
            {
                RowNumber = row.RowNumber,
                Name = row.Name,
                Slug = row.Slug,
                Description = row.Description
            };
            if (row.IsActive.HasValue) message.IsActive = row.IsActive.Value;
            request.Rows.Add(message);
        }
        return ToOutcome(await post.ImportTagsAsync(request, Headers(), cancellationToken: cancellationToken));
    }

    private async Task<ImportBatchOutcome> WritePostsAsync(
        ImportBatchContext context,
        IReadOnlyList<PostImportDataRow> rows,
        CancellationToken cancellationToken)
    {
        var lookup = new UserReferenceQuery { RequestedBy = context.RequestedBy };
        lookup.Usernames.AddRange(rows.Select(row => row.AuthorUsername)
            .Distinct(StringComparer.OrdinalIgnoreCase));
        var references = await auth.ResolveUsersAsync(lookup, Headers(), cancellationToken: cancellationToken);
        ThrowIfFailed(references.Result);
        var userIds = references.Users.ToDictionary(
            item => item.Username,
            item => item.UserId,
            StringComparer.OrdinalIgnoreCase);
        var localErrors = new List<ImportRowIssue>();
        var request = new PostImportBatch { Context = context, MayChangeStatus = references.RequesterMayPublish };
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            if (!userIds.TryGetValue(row.AuthorUsername, out var userId))
            {
                localErrors.Add(new ImportRowIssue(row.RowNumber, "author_not_found", "author_username",
                    $"Author '{row.AuthorUsername}' was not found."));
                continue;
            }
            var message = new PostImportRow
            {
                RowNumber = row.RowNumber,
                AuthorId = userId,
                CategorySlug = row.CategorySlug,
                Title = row.Title,
                Slug = row.Slug,
                Summary = row.Summary,
                Content = row.Content,
                ContentType = row.ContentType,
                Status = row.Status
            };
            if (row.IsFeatured.HasValue) message.IsFeatured = row.IsFeatured.Value;
            message.TagSlugs.AddRange(row.TagSlugs);
            message.SeriesSlugs.AddRange(row.SeriesSlugs);
            request.Rows.Add(message);
        }

        if (request.Rows.Count == 0)
            return new ImportBatchOutcome(
                0,
                0,
                0,
                localErrors.Count,
                localErrors);
        var remote = ToOutcome(await post.ImportPostsAsync(request, Headers(), cancellationToken: cancellationToken));
        return new ImportBatchOutcome(
            remote.Created,
            remote.Updated,
            remote.Skipped,
            remote.Failed + localErrors.Count,
            remote.Errors.Concat(localErrors).OrderBy(error => error.RowNumber).ToArray());
    }

    private Metadata Headers() => new() { { ExportSourceOptions.KeyHeader, sourceOptions.Value.ServiceKey } };

    private static ImportBatchOutcome ToOutcome(ImportBatchResult result)
    {
        ThrowIfFailed(result.Result);
        return new ImportBatchOutcome(
            result.Created,
            result.Updated,
            result.Skipped,
            result.Failed,
            result.Errors.Select(error => new ImportRowIssue(
                error.RowNumber,
                error.Code,
                error.Field,
                error.Message)).ToArray());
    }

    private static void ThrowIfFailed(Contracts.Protos.Common.ResponseResult? result)
    {
        if (result is null || result.Success) return;
        var message = result.Errors.FirstOrDefault()?.Message;
        throw new InvalidOperationException(string.IsNullOrWhiteSpace(message)
            ? $"Import destination failed with status {result.StatusCode}."
            : message);
    }
}
