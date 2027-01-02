using System.Globalization;
using System.Net.Mail;
using System.Text.Json;
using Contracts.Common;
using Contracts.Protos.Auth;
using Contracts.Protos.Jobs;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Contracts.Results;
using Jobs.Application.Broadcasts;
using Jobs.Application.Configurations;
using Jobs.Application.Exports;
using Jobs.Application.Interfaces;
using Jobs.Application.Imports;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Jobs.Application.Services;

public sealed class JobService(
    IJobsUnitOfWork uow,
    IExportFileStore files,
    IImportFileStore importFiles,
    IExportDefinitionRegistry definitions,
    IBroadcastJobSearchService broadcastSearch,
    IExportRelationResolver relations,
    BroadcastTemplateEngine broadcastTemplates,
    IEnumerable<IBroadcastChannelPublisher> broadcastPublishers,
    ICurrentUser currentUser,
    IOptions<JobsOptions> options,
    ILogger<JobService> logger) : IJobService
{
    private static readonly HashSet<string> CommentStatuses = new(StringComparer.Ordinal)
    {
        "pending",
        "approved",
        "spam",
        "rejected"
    };

    public async Task<ServiceResult<JobRecord>> CreateRoleExportAsync(
        RoleExportParams request, CancellationToken cancellationToken = default)
    {
        var permissionError = GetReadPermissionError("roles", out var userId);
        if (permissionError != null)
            return ServiceResult<JobRecord>.Failure(permissionError);

        var search = NormalizeSearch(request.Search);
        var format = NormalizeFormat(request.Format);
        if (ValidateExport(search, format, request.CreatedAtFrom, request.CreatedAtTo) is { } validationError)
            return InvalidExport(validationError);

        var grpcRequest = new RoleParams
        {
            Search = search ?? string.Empty,
            CreatedAtFrom = request.CreatedAtFrom?.Clone(),
            CreatedAtTo = request.CreatedAtTo?.Clone()
        };
        if (request.HasIsSystem) grpcRequest.IsSystem = request.IsSystem;
        if (request.HasIsActive) grpcRequest.IsActive = request.IsActive;
        return await AddExportResponseAsync(
            "roles", format, options.Value.AuthSourceUrl, grpcRequest, userId, cancellationToken);
    }

    public async Task<ServiceResult<JobRecord>> CreateUserExportAsync(
        UserExportParams request, CancellationToken cancellationToken = default)
    {
        var permissionError = GetReadPermissionError("users", out var userId);
        if (permissionError != null)
            return ServiceResult<JobRecord>.Failure(permissionError);

        var search = NormalizeSearch(request.Search);
        var format = NormalizeFormat(request.Format);
        var roleIds = NormalizeIds(request.RoleIds);
        var validationError = ValidateExport(search, format, request.CreatedAtFrom, request.CreatedAtTo)
            ?? (roleIds.Count > 500 ? "Too many role filters." :
                roleIds.Any(id => id <= 0) ? "Role IDs must be positive." : null);
        if (validationError != null) return InvalidExport(validationError);

        var grpcRequest = new UserParams
        {
            Search = search ?? string.Empty,
            CreatedAtFrom = request.CreatedAtFrom?.Clone(),
            CreatedAtTo = request.CreatedAtTo?.Clone()
        };
        if (request.HasIsActive) grpcRequest.IsActive = request.IsActive;
        grpcRequest.RoleIds.AddRange(roleIds);
        return await AddExportResponseAsync(
            "users", format, options.Value.AuthSourceUrl, grpcRequest, userId, cancellationToken);
    }

    public async Task<ServiceResult<JobRecord>> CreatePostExportAsync(
        PostExportParams request, CancellationToken cancellationToken = default)
    {
        var permissionError = GetReadPermissionError("posts", out var userId);
        if (permissionError != null)
            return ServiceResult<JobRecord>.Failure(permissionError);

        var search = NormalizeSearch(request.Search);
        var format = NormalizeFormat(request.Format);
        var authorIds = NormalizeIds(request.AuthorIds);
        var categoryIds = NormalizeIds(request.CategoryIds);
        var statuses = NormalizeStatuses(request.Statuses);
        var tagIds = NormalizeIds(request.TagIds);
        var seriesIds = NormalizeIds(request.SeriesIds);
        var idFilters = new[] { authorIds, categoryIds, tagIds, seriesIds };
        var validationError = ValidateExport(search, format, request.CreatedAtFrom, request.CreatedAtTo)
            ?? (IsAfter(request.PublishedAtFrom, request.PublishedAtTo)
                ? "Published start date must not be after end date." : null)
            ?? (idFilters.Any(ids => ids.Count > 500) ? "Too many ID filters." :
                idFilters.Any(ids => ids.Any(id => id <= 0)) ? "Filter IDs must be positive." :
                statuses.Count > 50 ? "Too many status filters." :
                statuses.Any(status => status.Length > 100) ? "A status filter is too long." : null);
        if (validationError != null) return InvalidExport(validationError);

        var grpcRequest = new PostParams
        {
            Search = search ?? string.Empty,
            CreatedAtFrom = request.CreatedAtFrom?.Clone(),
            CreatedAtTo = request.CreatedAtTo?.Clone(),
            PublishedAtFrom = request.PublishedAtFrom?.Clone(),
            PublishedAtTo = request.PublishedAtTo?.Clone()
        };
        grpcRequest.AuthorIds.AddRange(authorIds);
        grpcRequest.CategoryIds.AddRange(categoryIds);
        grpcRequest.Statuses.AddRange(statuses);
        if (request.HasIsFeatured) grpcRequest.IsFeatured = request.IsFeatured;
        grpcRequest.TagIds.AddRange(tagIds);
        grpcRequest.SeriesIds.AddRange(seriesIds);
        return await AddExportResponseAsync(
            "posts", format, options.Value.PostSourceUrl, grpcRequest, userId, cancellationToken);
    }

    public async Task<ServiceResult<JobRecord>> CreateCommentExportAsync(
        CommentExportParams request, CancellationToken cancellationToken = default)
    {
        var permissionError = GetReadPermissionError("comments", out var userId);
        if (permissionError != null)
            return ServiceResult<JobRecord>.Failure(permissionError);

        var search = NormalizeSearch(request.Search);
        var status = request.Status.Trim().ToLowerInvariant();
        var format = NormalizeFormat(request.Format);
        var validationError = ValidateExport(search, format, request.CreatedAtFrom, request.CreatedAtTo)
            ?? (status.Length > 0 && !CommentStatuses.Contains(status)
                ? "Invalid comment status."
                : null)
            ?? (request.PostId < 0 ? "Post ID must not be negative." : null);
        if (validationError != null) return InvalidExport(validationError);

        var grpcRequest = new AdminCommentParams
        {
            Search = search ?? string.Empty,
            Status = status,
            PostId = request.PostId,
            CreatedAtFrom = request.CreatedAtFrom?.Clone(),
            CreatedAtTo = request.CreatedAtTo?.Clone()
        };
        return await AddExportResponseAsync(
            "comments", format, options.Value.PostSourceUrl, grpcRequest, userId, cancellationToken);
    }

    public Task<ServiceResult<JobRecord>> CreateCategoryExportAsync(
        CategoryExportParams request, CancellationToken cancellationToken = default)
    {
        var grpcRequest = new CategoryParams
        {
            Search = NormalizeSearch(request.Search) ?? string.Empty,
            CreatedAtFrom = request.CreatedAtFrom?.Clone(),
            CreatedAtTo = request.CreatedAtTo?.Clone()
        };
        if (request.HasIsActive) grpcRequest.IsActive = request.IsActive;
        return CreateTaxonomyExportAsync(
            "categories", grpcRequest, request.Format, cancellationToken);
    }

    public Task<ServiceResult<JobRecord>> CreateSeriesExportAsync(
        SeriesExportParams request, CancellationToken cancellationToken = default)
    {
        var grpcRequest = new SeriesParams
        {
            Search = NormalizeSearch(request.Search) ?? string.Empty,
            CreatedAtFrom = request.CreatedAtFrom?.Clone(),
            CreatedAtTo = request.CreatedAtTo?.Clone()
        };
        if (request.HasIsActive) grpcRequest.IsActive = request.IsActive;
        return CreateTaxonomyExportAsync(
            "series", grpcRequest, request.Format, cancellationToken);
    }

    public Task<ServiceResult<JobRecord>> CreateTagExportAsync(
        TagExportParams request, CancellationToken cancellationToken = default)
    {
        var grpcRequest = new TagParams
        {
            Search = NormalizeSearch(request.Search) ?? string.Empty,
            CreatedAtFrom = request.CreatedAtFrom?.Clone(),
            CreatedAtTo = request.CreatedAtTo?.Clone()
        };
        if (request.HasIsActive) grpcRequest.IsActive = request.IsActive;
        return CreateTaxonomyExportAsync(
            "tags", grpcRequest, request.Format, cancellationToken);
    }

    public async Task<ServiceResult<JobRecord>> CreateShortLinkExportAsync(
        ShortLinkExportParams request, CancellationToken cancellationToken = default)
    {
        var permissionError = GetReadPermissionError("short_links", out var userId);
        if (permissionError != null)
            return ServiceResult<JobRecord>.Failure(permissionError);

        var search = NormalizeSearch(request.Search);
        var format = NormalizeFormat(request.Format);
        var validationError = ValidateExport(search, format, null, null)
            ?? (request.Status is not ("" or "active" or "disabled" or "expired") ? "Invalid link status." :
                request.TargetType is not ("" or "post" or "author" or "url") ? "Invalid link target type." :
                request.Origin is not ("" or "admin" or "share") ? "Invalid link origin." : null);
        if (validationError != null) return InvalidExport(validationError);

        var grpcRequest = new ShortLinkParams
        {
            Search = search ?? string.Empty,
            Status = request.Status,
            TargetType = request.TargetType,
            Origin = request.Origin
        };
        if (request.HasHasPassword) grpcRequest.HasPassword = request.HasPassword;
        return await AddExportResponseAsync(
            "short_links", format, options.Value.PostSourceUrl, grpcRequest, userId, cancellationToken);
    }

    public async Task<ServiceResult<JobRecord>> CreateNewsletterSubscriptionExportAsync(
        NewsletterSubscriptionExportParams request,
        CancellationToken cancellationToken = default)
    {
        var permissionError = GetReadPermissionError("notifications", out var userId);
        if (permissionError != null)
            return ServiceResult<JobRecord>.Failure(permissionError);

        var search = NormalizeSearch(request.Search);
        var format = NormalizeFormat(request.Format);
        if (ValidateExport(
                search,
                format,
                request.SubscribedAtFrom,
                request.SubscribedAtTo) is { } validationError)
        {
            return InvalidExport(validationError);
        }

        var grpcRequest = new SubscriberParams
        {
            Search = search ?? string.Empty,
            SubscribedAtFrom = request.SubscribedAtFrom?.Clone(),
            SubscribedAtTo = request.SubscribedAtTo?.Clone()
        };
        if (request.HasIsActive) grpcRequest.IsActive = request.IsActive;
        return await AddExportResponseAsync(
            "newsletter-subscriptions",
            format,
            options.Value.NotificationSourceUrl,
            grpcRequest,
            userId,
            cancellationToken);
    }

    public async Task<ServiceResult<JobRecord>> CreateTelegramSubscriptionExportAsync(
        TelegramSubscriptionExportParams request,
        CancellationToken cancellationToken = default)
    {
        var permissionError = GetReadPermissionError("notifications", out var userId);
        if (permissionError != null)
            return ServiceResult<JobRecord>.Failure(permissionError);

        var search = NormalizeSearch(request.Search);
        var format = NormalizeFormat(request.Format);
        if (ValidateExport(
                search,
                format,
                request.SubscribedAtFrom,
                request.SubscribedAtTo) is { } validationError)
        {
            return InvalidExport(validationError);
        }

        var grpcRequest = new SubscriberParams
        {
            Search = search ?? string.Empty,
            SubscribedAtFrom = request.SubscribedAtFrom?.Clone(),
            SubscribedAtTo = request.SubscribedAtTo?.Clone()
        };
        if (request.HasIsActive) grpcRequest.IsActive = request.IsActive;
        return await AddExportResponseAsync(
            "telegram-subscriptions",
            format,
            options.Value.NotificationSourceUrl,
            grpcRequest,
            userId,
            cancellationToken);
    }

    public async Task<ServiceResult<JobRecord>> CreateBroadcastExportAsync(
        BroadcastExportParams request,
        CancellationToken cancellationToken = default)
    {
        var permissionError = GetReadPermissionError("notifications", out var userId);
        if (permissionError != null)
            return ServiceResult<JobRecord>.Failure(permissionError);

        var format = NormalizeFormat(request.Format);
        if (ValidateExport(
                null,
                format,
                request.CreatedAtFrom,
                request.CreatedAtTo) is { } validationError)
        {
            return InvalidExport(validationError);
        }

        var grpcRequest = new BroadcastListParams
        {
            CreatedAtFrom = request.CreatedAtFrom?.Clone(),
            CreatedAtTo = request.CreatedAtTo?.Clone()
        };
        if (!string.IsNullOrWhiteSpace(request.JobId))
        {
            if (!TryParseJobId(request.JobId.Trim(), out var jobId))
                return InvalidExport("Invalid job ID.");
            grpcRequest.JobId = jobId.ToString(CultureInfo.InvariantCulture);
        }
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var rawStatus = request.Status.Trim();
            if (int.TryParse(rawStatus, out _) ||
                !System.Enum.TryParse<JobStatus>(rawStatus, true, out var status) ||
                !System.Enum.IsDefined(status))
            {
                return InvalidExport("Invalid broadcast status.");
            }
            grpcRequest.Status = status.ToString();
        }
        if (request.HasIsScheduled) grpcRequest.IsScheduled = request.IsScheduled;

        return await AddExportResponseAsync(
            "broadcasts",
            format,
            options.Value.JobsSourceUrl,
            grpcRequest,
            userId,
            cancellationToken);
    }

    public async Task<ServiceResult<JobRecord>> CreateBroadcastAsync(
        BroadcastCreation request,
        CancellationToken cancellationToken = default)
    {
        var permissionError = GetActionPermissionError("notifications", 4, out var userId);
        if (permissionError != null)
            return ServiceResult<JobRecord>.Failure(permissionError);

        if (!TryParseBroadcastChannel(request.Channel, out var channel))
            return InvalidBroadcast("Unsupported broadcast channel.", "channel");
        if (!broadcastPublishers.Any(publisher => publisher.Channel == channel))
            return InvalidBroadcast(
                $"Broadcast channel '{channel}' is not configured yet.", "channel");

        var subject = request.Subject.Trim();
        var content = request.Content;
        var validationError = ValidateBroadcast(
            channel,
            subject,
            content,
            request.Recipients.Count);
        if (validationError != null)
            return InvalidBroadcast(validationError.Value.Message, validationError.Value.Target);

        var recipients = new List<BroadcastJobRecipient>(request.Recipients.Count);
        var uniqueAddresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var recipient in request.Recipients)
        {
            if (!TryNormalizeRecipient(channel, recipient.Address, out var address))
                return InvalidBroadcast(
                    $"Invalid recipient address '{recipient.Address}'.", "recipients");
            if (!uniqueAddresses.Add(address)) continue;

            var displayName = string.IsNullOrWhiteSpace(recipient.DisplayName)
                ? null
                : recipient.DisplayName.Trim();
            if (displayName?.Length > 200)
                return InvalidBroadcast(
                    "Recipient display name must not exceed 200 characters.", "recipients");

            recipients.Add(new BroadcastJobRecipient(
                recipient.SubscriberId,
                address,
                displayName));
        }

        if (recipients.Count == 0)
            return InvalidBroadcast("At least one recipient is required.", "recipients");
        if (!broadcastTemplates.TryCompile(subject, content, out _, out var templateError))
            return InvalidBroadcast(templateError, "content");

        var now = DateTime.UtcNow;
        if (!TryGetScheduledAt(request.ScheduledAt, now, out var scheduledAt, out var scheduleError))
            return InvalidBroadcast(scheduleError, "scheduledAt");

        var envelope = new CreateBroadcastJob(
            channel,
            subject,
            content,
            recipients,
            now);
        var job = new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = userId,
            RequestJson = BroadcastJobSerializer.Serialize(envelope),
            ScheduledAt = scheduledAt,
            CreatedAt = now,
            UpdatedAt = now
        };
        await uow.Jobs.AddAsync(job, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<JobRecord>.Success(ToResponse(job));
    }

    public async Task<ServiceResult<BroadcastPreviewResult>> PreviewBroadcastAsync(
        BroadcastPreviewRequest request,
        CancellationToken cancellationToken = default)
    {
        var permissionError = GetActionPermissionError("notifications", 4, out _);
        if (permissionError != null)
            return ServiceResult<BroadcastPreviewResult>.Failure(permissionError);

        if (!TryParseBroadcastChannel(request.Channel, out var channel))
            return InvalidBroadcastPreview("Unsupported broadcast channel.", "channel");
        if (!broadcastPublishers.Any(publisher => publisher.Channel == channel))
            return InvalidBroadcastPreview(
                $"Broadcast channel '{channel}' is not configured yet.", "channel");

        var subject = request.Subject.Trim();
        var content = request.Content;
        var validationError = ValidateBroadcast(channel, subject, content, 1);
        if (validationError != null)
            return InvalidBroadcastPreview(
                validationError.Value.Message,
                validationError.Value.Target);
        if (!TryNormalizeRecipient(channel, request.RecipientAddress, out var address))
            return InvalidBroadcastPreview("Invalid preview recipient address.", "recipientAddress");
        if (!broadcastTemplates.TryCompile(
                subject,
                content,
                out var compiled,
                out var templateError))
            return InvalidBroadcastPreview(templateError, "content");

        var preview = new CreateBroadcastJob(
            channel,
            subject,
            content,
            [new BroadcastJobRecipient(0, address, request.RecipientDisplayName)],
            DateTime.UtcNow);
        var rendered = await compiled.RenderAsync(preview, preview.Recipients[0]);
        return ServiceResult<BroadcastPreviewResult>.Success(new BroadcastPreviewResult
        {
            Subject = rendered.Subject,
            Content = rendered.Content
        });
    }

    public async Task<ServiceResult<BroadcastCatalog>> ListBroadcastsAsync(
        BroadcastListParams request,
        CancellationToken cancellationToken = default)
    {
        var permissionError = GetReadPermissionError("notifications", out _);
        if (permissionError != null)
            return ServiceResult<BroadcastCatalog>.Failure(permissionError);

        return await ListBroadcastsCoreAsync(request, cancellationToken);
    }

    public Task<ServiceResult<BroadcastCatalog>> ListBroadcastsForExportAsync(
        BroadcastListParams request,
        CancellationToken cancellationToken = default) =>
        ListBroadcastsCoreAsync(request, cancellationToken);

    private async Task<ServiceResult<BroadcastCatalog>> ListBroadcastsCoreAsync(
        BroadcastListParams request,
        CancellationToken cancellationToken)
    {

        if (!string.IsNullOrEmpty(request.After) && !string.IsNullOrEmpty(request.Before))
            return InvalidBroadcastCatalog(
                "Use either before or after, not both.", "before", "invalid_cursor");

        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        CursorPayload? cursorPayload = null;
        DateTime? cursorCreatedAt = null;
        if (!string.IsNullOrEmpty(cursor))
        {
            cursorPayload = CursorHelper.Decode<CursorPayload>(cursor);
            if (cursorPayload.CreatedAtTicks <= 0 || cursorPayload.LastId <= 0)
                throw new InvalidOperationException();
            cursorCreatedAt = DateTime.SpecifyKind(
                new DateTime(cursorPayload.CreatedAtTicks),
                DateTimeKind.Utc);
        }

        long? jobId = null;
        if (!string.IsNullOrWhiteSpace(request.JobId))
        {
            if (!TryParseJobId(request.JobId.Trim(), out var parsedJobId))
                return InvalidBroadcastCatalog(
                    "Invalid job ID.", "jobId", "invalid_job_id");
            jobId = parsedJobId;
        }

        JobStatus? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var rawStatus = request.Status.Trim();
            if (int.TryParse(rawStatus, out _) ||
                !System.Enum.TryParse<JobStatus>(rawStatus, true, out var parsedStatus) ||
                !System.Enum.IsDefined(parsedStatus))
                return InvalidBroadcastCatalog(
                    "Invalid broadcast status.", "status", "invalid_status");
            status = parsedStatus;
        }

        if (IsAfter(request.CreatedAtFrom, request.CreatedAtTo))
            return InvalidBroadcastCatalog(
                "Created start date must not be after end date.",
                "createdAtFrom",
                "invalid_date_range");

        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        var hasAfter = !string.IsNullOrEmpty(request.After);
        var query = new BroadcastJobQuery(
            limit,
            jobId,
            status,
            request.HasIsScheduled ? request.IsScheduled : null,
            request.CreatedAtFrom?.ToDateTime(),
            request.CreatedAtTo?.ToDateTime(),
            cursorCreatedAt,
            cursorPayload?.LastId ?? 0,
            hasBefore);
        IReadOnlyList<JobEntity> jobs;
        if (HasBroadcastFilters(query))
        {
            var ids = await broadcastSearch.SearchIdsAsync(query, cancellationToken);
            var jobsById = await uow.Jobs.FindBroadcastsAsync(ids, cancellationToken);
            jobs = ids
                .Where(jobsById.ContainsKey)
                .Select(id => jobsById[id])
                .ToArray();
        }
        else
        {
            jobs = await uow.Jobs.ListBroadcastsAsync(query, cancellationToken);
        }
        var page = CursorPagination.ProcessPage(
            jobs.ToList(),
            limit,
            hasAfter,
            hasBefore,
            EncodeBroadcastCursor,
            reverse: hasBefore);

        var response = new BroadcastCatalog
        {
            Before = page.BeforeCursor ?? string.Empty,
            After = page.AfterCursor ?? string.Empty
        };
        try
        {
            response.Broadcasts.AddRange(page.Items.Select(ToBroadcastRecord));
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or JsonException)
        {
            return ServiceResult<BroadcastCatalog>.Failure(
                ServiceError.Internal("Broadcast metadata is invalid.", "invalid_broadcast_metadata"));
        }

        try
        {
            var requestedByNames = await relations.GetUserNamesAsync(
                response.Broadcasts.Select(broadcast => broadcast.RequestedBy),
                cancellationToken);
            foreach (var broadcast in response.Broadcasts)
            {
                if (requestedByNames.TryGetValue(broadcast.RequestedBy, out var requestedByName))
                    broadcast.RequestedByName = requestedByName;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return ServiceResult<BroadcastCatalog>.Failure(
                ServiceError.Internal(
                    "Unable to resolve broadcast requester names.",
                    "broadcast_requester_lookup_failed"));
        }

        return ServiceResult<BroadcastCatalog>.Success(response);
    }

    public async Task<ServiceResult<BroadcastDetail>> GetBroadcastAsync(
        JobLookup request,
        CancellationToken cancellationToken = default)
    {
        var permissionError = GetReadPermissionError("notifications", out _);
        if (permissionError != null)
            return ServiceResult<BroadcastDetail>.Failure(permissionError);
        if (!TryParseJobId(request.Id, out var id))
            return ServiceResult<BroadcastDetail>.Failure(
                ServiceError.Validation("Invalid job ID.", "id", "invalid_job_id"));

        var job = await uow.Jobs.FindBroadcastAsync(id, cancellationToken);
        if (job == null)
            return ServiceResult<BroadcastDetail>.Failure(
                ServiceError.NotFound("Broadcast not found.", "broadcast_not_found"));

        try
        {
            var envelope = BroadcastJobSerializer.Parse(job);
            var response = new BroadcastDetail
            {
                Broadcast = ToBroadcastRecord(job, envelope),
                Content = envelope.ContentTemplate
            };
            response.Recipients.AddRange(envelope.Recipients.Select(recipient =>
                new BroadcastRecipient
                {
                    SubscriberId = recipient.SubscriberId,
                    Address = recipient.Address,
                    DisplayName = recipient.DisplayName ?? string.Empty
                }));
            return ServiceResult<BroadcastDetail>.Success(response);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or JsonException)
        {
            return ServiceResult<BroadcastDetail>.Failure(
                ServiceError.Internal("Broadcast metadata is invalid.", "invalid_broadcast_metadata"));
        }
    }

    public async Task<ServiceResult<BroadcastCancellationResult>> CancelBroadcastAsync(
        JobLookup request,
        CancellationToken cancellationToken = default)
    {
        var permissionError = GetActionPermissionError("notifications", 4, out _);
        if (permissionError != null)
            return ServiceResult<BroadcastCancellationResult>.Failure(permissionError);
        if (!TryParseJobId(request.Id, out var id))
            return ServiceResult<BroadcastCancellationResult>.Failure(
                ServiceError.Validation("Invalid job ID.", "id", "invalid_job_id"));
        if (await uow.Jobs.FindBroadcastAsync(id, cancellationToken) == null)
            return ServiceResult<BroadcastCancellationResult>.Failure(
                ServiceError.NotFound("Broadcast not found.", "broadcast_not_found"));

        var now = DateTime.UtcNow;
        // One statement, because a worker may start the broadcast at this moment.
        var cancelled = await uow.Jobs.Query()
            .Where(job => job.Id == id && job.JobType == JobType.Broadcast && job.Status == JobStatus.Pending)
            .ExecuteUpdateAsync(update => update
                .SetProperty(job => job.Status, JobStatus.Cancelled)
                .SetProperty(job => job.CompletedAt, now)
                .SetProperty(job => job.UpdatedAt, now), cancellationToken);
        return cancelled == 1
            ? ServiceResult<BroadcastCancellationResult>.Success(new BroadcastCancellationResult { Success = true })
            : ServiceResult<BroadcastCancellationResult>.Failure(ServiceError.Conflict(
                "Only a broadcast that is waiting can be cancelled.", "broadcast_not_waiting"));
    }

    public async Task<ServiceResult<BroadcastDeletionResult>> DeleteBroadcastAsync(
        JobLookup request,
        CancellationToken cancellationToken = default)
    {
        var permissionError = GetActionPermissionError("notifications", 8, out _);
        if (permissionError != null)
            return ServiceResult<BroadcastDeletionResult>.Failure(permissionError);
        if (!TryParseJobId(request.Id, out var id))
            return ServiceResult<BroadcastDeletionResult>.Failure(
                ServiceError.Validation("Invalid job ID.", "id", "invalid_job_id"));

        var job = await uow.Jobs.FindBroadcastAsync(id, cancellationToken);
        if (job == null)
            return ServiceResult<BroadcastDeletionResult>.Failure(
                ServiceError.NotFound("Broadcast not found.", "broadcast_not_found"));
        if (!CanDeleteBroadcast(job))
            return ServiceResult<BroadcastDeletionResult>.Failure(
                ServiceError.Conflict(
                    "Only completed, failed or cancelled broadcasts can be deleted.",
                    "broadcast_not_finished"));

        await uow.Jobs.DeleteAsync(job, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<BroadcastDeletionResult>.Success(
            new BroadcastDeletionResult { Success = true });
    }

    public async Task<ServiceResult<BroadcastBatchDeletionResult>> DeleteBroadcastsAsync(
        BroadcastBatchDeletion request,
        CancellationToken cancellationToken = default)
    {
        var permissionError = GetActionPermissionError("notifications", 8, out _);
        if (permissionError != null)
            return ServiceResult<BroadcastBatchDeletionResult>.Failure(permissionError);

        var ids = new HashSet<long>();
        foreach (var rawId in request.Ids)
        {
            if (!TryParseJobId(rawId.Trim(), out var id))
                return ServiceResult<BroadcastBatchDeletionResult>.Failure(
                    ServiceError.Validation("Invalid job ID.", "ids", "invalid_job_id"));
            ids.Add(id);
        }

        var jobsById = await uow.Jobs.FindBroadcastsAsync(ids, cancellationToken);
        if (jobsById.Values.Any(job => !CanDeleteBroadcast(job)))
            return ServiceResult<BroadcastBatchDeletionResult>.Failure(
                ServiceError.Conflict(
                    "Only completed, failed or cancelled broadcasts can be deleted.",
                    "broadcast_not_finished"));

        foreach (var job in jobsById.Values)
            await uow.Jobs.DeleteAsync(job, cancellationToken);

        if (jobsById.Count > 0)
            await uow.SaveChangesAsync(cancellationToken);

        return ServiceResult<BroadcastBatchDeletionResult>.Success(
            new BroadcastBatchDeletionResult { DeletedCount = jobsById.Count });
    }

    public async Task<ServiceResult<IReadOnlyDictionary<long, BroadcastJobNotification>>>
        GetBroadcastNotificationsAsync(
            IReadOnlyCollection<long> ids,
            CancellationToken cancellationToken = default)
    {
        var authenticationError = GetAuthenticationError(out var userId);
        if (authenticationError != null)
            return ServiceResult<IReadOnlyDictionary<long, BroadcastJobNotification>>.Failure(
                authenticationError);
        if (!currentUser.HasPermission("notifications:1") &&
            !currentUser.HasPermission("notifications:4"))
            return ServiceResult<IReadOnlyDictionary<long, BroadcastJobNotification>>.Failure(
                ServiceError.Forbidden());
        if (ids.Count == 0)
            return ServiceResult<IReadOnlyDictionary<long, BroadcastJobNotification>>.Success(
                new Dictionary<long, BroadcastJobNotification>());

        var entities = currentUser.HasPermission("notifications:1")
            ? await uow.Jobs.FindBroadcastsAsync(ids, cancellationToken)
            : await uow.Jobs.FindOwnedAsync(userId, ids, cancellationToken);
        var result = new Dictionary<long, BroadcastJobNotification>(entities.Count);
        foreach (var (id, entity) in entities)
        {
            if (entity.JobType != JobType.Broadcast) continue;
            try
            {
                result[id] = ToBroadcastNotification(entity);
            }
            catch (Exception exception) when (
                exception is InvalidOperationException or JsonException)
            { }
        }

        return ServiceResult<IReadOnlyDictionary<long, BroadcastJobNotification>>.Success(result);
    }

    public async Task<ServiceResult<JobRecord>> GetAsync(
        JobLookup request,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseJobId(request.Id, out var id))
            return ServiceResult<JobRecord>.Failure(
                ServiceError.Validation("Invalid job ID.", "id", "invalid_job_id"));
        var authenticationError = GetAuthenticationError(out var userId);
        if (authenticationError != null)
            return ServiceResult<JobRecord>.Failure(authenticationError);

        var job = await uow.Jobs.FindOwnedAsync(id, userId, cancellationToken);
        if (job == null)
            return ServiceResult<JobRecord>.Failure(
                ServiceError.NotFound("Job not found.", "job_not_found"));

        try
        {
            if (!CanAccess(job))
                return ServiceResult<JobRecord>.Failure(ServiceError.Forbidden());
            return ServiceResult<JobRecord>.Success(ToResponse(job));
        }
        catch (InvalidOperationException)
        {
            return ServiceResult<JobRecord>.Failure(
                ServiceError.Internal("Job metadata is invalid.", "invalid_job_metadata"));
        }
    }

    public async Task<ServiceResult<TransferJobCatalog>> ListTransfersAsync(
        TransferJobQuery request,
        CancellationToken cancellationToken = default)
    {
        var authenticationError = GetAuthenticationError(out var userId);
        if (authenticationError != null)
            return ServiceResult<TransferJobCatalog>.Failure(authenticationError);

        var limit = Math.Clamp(request.Limit <= 0 ? 20 : request.Limit, 1, 50);
        var response = new TransferJobCatalog();
        const int batchSize = 50;
        DateTime? beforeCreatedAt = null;
        long beforeId = 0;

        while (response.Jobs.Count < limit)
        {
            var entities = await uow.Jobs.ListOwnedTransfersAsync(
                userId,
                batchSize,
                beforeCreatedAt,
                beforeId,
                cancellationToken);
            if (entities.Count == 0) break;

            foreach (var entity in entities)
            {
                try
                {
                    if (CanAccess(entity)) response.Jobs.Add(ToResponse(entity));
                }
                catch (InvalidOperationException)
                {
                }

                if (response.Jobs.Count == limit) break;
            }

            if (response.Jobs.Count == limit || entities.Count < batchSize) break;
            var last = entities[^1];
            beforeCreatedAt = last.CreatedAt;
            beforeId = last.Id;
        }

        return ServiceResult<TransferJobCatalog>.Success(response);
    }
    public async Task<ServiceResult<IReadOnlyDictionary<long, ExportJob>>> GetOwnedAsync(
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken = default)
    {
        var authenticationError = GetAuthenticationError(out var userId);
        if (authenticationError != null)
            return ServiceResult<IReadOnlyDictionary<long, ExportJob>>.Failure(authenticationError);
        if (ids.Count == 0)
            return ServiceResult<IReadOnlyDictionary<long, ExportJob>>.Success(
                new Dictionary<long, ExportJob>());

        var entities = await uow.Jobs.FindOwnedAsync(userId, ids, cancellationToken);
        var result = new Dictionary<long, ExportJob>(entities.Count);
        foreach (var (id, entity) in entities)
        {
            ExportJob export;
            try
            {
                export = ExportJob.ToModel(entity);
            }
            catch (InvalidOperationException)
            {
                continue;
            }

            if (CanRead(export.ResourceType)) result[id] = export;
        }

        return ServiceResult<IReadOnlyDictionary<long, ExportJob>>.Success(result);
    }

    public async Task<ServiceResult<ExportDownload>> WaitForDownloadAsync(
        JobLookup request, CancellationToken cancellationToken = default)
    {
        if (!TryParseJobId(request.Id, out var id))
            return ServiceResult<ExportDownload>.Failure(
                ServiceError.Validation("Invalid job ID.", "id", "invalid_job_id"));
        var authorized = await FindAuthorizedExportAsync(id, cancellationToken);
        if (!authorized.IsSuccess)
            return ServiceResult<ExportDownload>.Failure(authorized.Errors);

        var (current, exportRequest) = authorized.Value!;
        var userId = current.RequestedBy;
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        wait.CancelAfter(TimeSpan.FromMinutes(options.Value.WaitTimeoutMinutes));
        try
        {
            while (true)
            {
                if (current.Status == JobStatus.Completed) return OpenDownload(current, exportRequest);
                if (current.Status == JobStatus.Failed)
                    return ServiceResult<ExportDownload>.Failure(
                        new ServiceError(502, "export_job_failed", $"{current.Error} Job: {current.Id}"));

                await Task.Delay(TimeSpan.FromSeconds(options.Value.PollIntervalSeconds), wait.Token);
                current = await uow.Jobs.FindOwnedAsync(id, userId, wait.Token);
                if (current == null)
                    return ServiceResult<ExportDownload>.Failure(
                        ServiceError.NotFound("Job not found.", "job_not_found"));
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ServiceResult<ExportDownload>.Failure(new ServiceError(
                504, "export_timeout", $"Export is still running. Job: {id}"));
        }
    }

    public async Task<ServiceResult<ExportDownload>> DownloadAsync(
        JobLookup request, CancellationToken cancellationToken = default)
    {
        if (!TryParseJobId(request.Id, out var id))
            return ServiceResult<ExportDownload>.Failure(
                ServiceError.Validation("Invalid job ID.", "id", "invalid_job_id"));
        var authorized = await FindAuthorizedExportAsync(id, cancellationToken);
        return authorized.IsSuccess
            ? OpenDownload(authorized.Value!.Job, authorized.Value.Request)
            : ServiceResult<ExportDownload>.Failure(authorized.Errors);
    }

    public async Task<int> CleanupAsync(CancellationToken cancellationToken = default)
    {
        var completedBefore = DateTime.UtcNow.AddHours(-options.Value.CleanupRetentionHours);
        var batchSize = options.Value.CleanupBatchSize;
        var deletedTotal = 0;
        long afterId = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            var expired = await uow.Jobs.FindExpiredBatchAsync(
                completedBefore, afterId, batchSize, cancellationToken);
            if (expired.Count == 0) break;

            afterId = expired[^1].Id;
            var deletableIds = new List<long>(expired.Count);
            foreach (var job in expired)
            {
                if (cancellationToken.IsCancellationRequested) break;
                if (TryDeleteFile(job)) deletableIds.Add(job.Id);
            }

            if (deletableIds.Count > 0)
            {
                using var finalization = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                deletedTotal += await uow.Jobs.DeleteExpiredAsync(
                    deletableIds, completedBefore, finalization.Token);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (expired.Count < batchSize) break;
        }

        var deletedUploads = await CleanupExpiredUploadsAsync(
            completedBefore,
            batchSize,
            cancellationToken);

        logger.LogInformation(
            "Deleted {DeletedJobs} completed jobs and {DeletedUploads} abandoned import uploads before {CompletedBefore}",
            deletedTotal,
            deletedUploads,
            completedBefore);
        return deletedTotal + deletedUploads;
    }

    private async Task<int> CleanupExpiredUploadsAsync(
        DateTime updatedBefore,
        int batchSize,
        CancellationToken cancellationToken)
    {
        var deletedTotal = 0;
        long afterId = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            var expired = await uow.ImportUploads.FindExpiredUnattachedBatchAsync(
                updatedBefore,
                afterId,
                batchSize,
                cancellationToken);
            if (expired.Count == 0) break;

            afterId = expired[^1].Id;
            foreach (var upload in expired)
            {
                using var finalization = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                if (!await uow.ImportUploads.DeleteExpiredUnattachedAsync(
                        upload.Id,
                        updatedBefore,
                        finalization.Token))
                    continue;

                deletedTotal++;
                DeleteAbandonedUploadFiles(upload);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (expired.Count < batchSize) break;
        }
        return deletedTotal;
    }

    private void DeleteAbandonedUploadFiles(ImportUploadEntity upload)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal)
        {
            upload.PartialFileKey,
            $"{upload.Id}.{upload.Format}"
        };
        if (!string.IsNullOrWhiteSpace(upload.FileKey)) keys.Add(upload.FileKey);

        foreach (var key in keys.Where(key => !string.IsNullOrWhiteSpace(key)))
        {
            try
            {
                importFiles.Delete(key);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                logger.LogWarning(
                    exception,
                    "Unable to delete file {FileKey} for abandoned import upload {UploadId}",
                    key,
                    upload.Id);
            }
        }
    }

    private bool TryDeleteFile(JobEntity job)
    {
        if (job.JobType == JobType.Import) return TryDeleteImportFiles(job);
        if (string.IsNullOrWhiteSpace(job.FileKey)) return true;

        try
        {
            files.Delete(job.FileKey);
            return true;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            logger.LogWarning(
                exception,
                "Unable to delete file {FileKey} for expired job {JobId}; the job will be retried later",
                job.FileKey,
                job.Id);
            return false;
        }
    }

    private bool TryDeleteImportFiles(JobEntity job)
    {
        try
        {
            var request = ImportJobSerializer.Parse(job);
            importFiles.Delete(request.FileKey);
            if (!string.IsNullOrWhiteSpace(job.FileKey)) importFiles.Delete(job.FileKey);
            if (!string.IsNullOrWhiteSpace(job.ResultJson))
            {
                var checkpoint = JsonSerializer.Deserialize<ImportCheckpoint>(job.ResultJson);
                for (var index = 0; index < (checkpoint?.NextBatchIndex ?? 0); index++)
                {
                    importFiles.Delete($"{job.Id}-{index}.import-errors.part");
                    importFiles.Delete($"{job.Id}-{index}.import-errors.part.partial");
                }
                importFiles.Delete(
                    $"{job.Id}-{checkpoint?.NextBatchIndex ?? 0}.import-errors.part.partial");
            }
            return true;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException)
        {
            logger.LogWarning(exception, "Unable to delete files for expired import job {JobId}", job.Id);
            return false;
        }
    }

    private async Task<ServiceResult<JobRecord>> CreateTaxonomyExportAsync<TRequest>(
        string resourceType,
        TRequest request,
        string rawFormat,
        CancellationToken cancellationToken)
        where TRequest : IMessage<TRequest>
    {
        var permissionError = GetReadPermissionError(resourceType, out var userId);
        if (permissionError != null)
            return ServiceResult<JobRecord>.Failure(permissionError);

        var (search, createdAtFrom, createdAtTo) = request switch
        {
            CategoryParams item => (item.Search, item.CreatedAtFrom, item.CreatedAtTo),
            SeriesParams item => (item.Search, item.CreatedAtFrom, item.CreatedAtTo),
            TagParams item => (item.Search, item.CreatedAtFrom, item.CreatedAtTo),
            _ => (string.Empty, null, null)
        };
        var format = NormalizeFormat(rawFormat);
        if (ValidateExport(search, format, createdAtFrom, createdAtTo) is { } validationError)
            return InvalidExport(validationError);

        var job = await AddExportJobAsync(
            resourceType, format, options.Value.PostSourceUrl, request, userId, cancellationToken);
        return job.IsSuccess
            ? ServiceResult<JobRecord>.Success(ToResponse(job.Value!))
            : ServiceResult<JobRecord>.Failure(job.Errors);
    }

    private async Task<ServiceResult<JobRecord>> AddExportResponseAsync<TRequest>(
        string definitionKey,
        string format,
        string sourceUrl,
        TRequest request,
        long userId,
        CancellationToken cancellationToken)
        where TRequest : IMessage
    {
        var job = await AddExportJobAsync(
            definitionKey, format, sourceUrl, request, userId, cancellationToken);
        return job.IsSuccess
            ? ServiceResult<JobRecord>.Success(ToResponse(job.Value!))
            : ServiceResult<JobRecord>.Failure(job.Errors);
    }

    private async Task<ServiceResult<JobEntity>> AddExportJobAsync<TRequest>(
        string definitionKey,
        string format,
        string sourceUrl,
        TRequest request,
        long userId,
        CancellationToken cancellationToken)
        where TRequest : IMessage
    {
        var definition = definitions.Get(definitionKey);
        if (definition.RequestType != typeof(TRequest))
            return ServiceResult<JobEntity>.Failure(ServiceError.Internal(
                $"Request type does not match export '{definitionKey}'.", "export_definition_mismatch"));

        var envelope = new CreateExportJob(
            definition.Key,
            definition.ResourceType,
            format,
            definition.Source,
            sourceUrl,
            definition.ServiceName,
            definition.MethodName,
            definition.Columns.Select(column => column.Header).ToArray(),
            JsonFormatter.Default.Format(request));
        var job = new JobEntity
        {
            JobType = JobType.Export,
            RequestedBy = userId,
            RequestJson = System.Text.Json.JsonSerializer.Serialize(envelope)
        };
        await uow.Jobs.AddAsync(job, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<JobEntity>.Success(job);
    }

    private async Task<ServiceResult<AuthorizedExport>> FindAuthorizedExportAsync(
        long id, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return ServiceResult<AuthorizedExport>.Failure(
                ServiceError.Validation("Invalid job ID.", "id", "invalid_job_id"));
        var authenticationError = GetAuthenticationError(out var userId);
        if (authenticationError != null)
            return ServiceResult<AuthorizedExport>.Failure(authenticationError);

        var job = await uow.Jobs.FindOwnedAsync(id, userId, cancellationToken);
        if (job == null)
            return ServiceResult<AuthorizedExport>.Failure(
                ServiceError.NotFound("Job not found.", "job_not_found"));

        CreateExportJob request;
        try
        {
            request = ExportJobSerializer.Parse(job);
        }
        catch (InvalidOperationException)
        {
            return ServiceResult<AuthorizedExport>.Failure(
                ServiceError.Internal("Export job metadata is invalid.", "invalid_export_metadata"));
        }

        if (!CanRead(request.ResourceType))
            return ServiceResult<AuthorizedExport>.Failure(ServiceError.Forbidden());
        return ServiceResult<AuthorizedExport>.Success(new AuthorizedExport(job, request));
    }

    private ServiceResult<ExportDownload> OpenDownload(JobEntity job, CreateExportJob request)
    {
        if (job.Status != JobStatus.Completed)
            return ServiceResult<ExportDownload>.Failure(
                ServiceError.FailedPrecondition("Export is not ready.", "export_not_ready"));
        if (string.IsNullOrWhiteSpace(job.FileKey))
            return ServiceResult<ExportDownload>.Failure(
                ServiceError.Internal("Export file metadata is missing.", "export_file_metadata_missing"));
        if (!files.Exists(job.FileKey))
            return ServiceResult<ExportDownload>.Failure(
                ServiceError.NotFound("Export file is no longer available.", "export_file_not_found"));

        var format = NormalizeFormat(request.Format);
        return ServiceResult<ExportDownload>.Success(new ExportDownload(
            job.Id,
            files.OpenRead(job.FileKey),
            job.FileName ?? $"{request.ResourceType}-{job.Id}.{format}",
            job.FileSize ?? files.GetLength(job.FileKey),
            ContentType(format)));
    }

    private ServiceError? GetAuthenticationError(out long userId)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId <= 0)
        {
            userId = 0;
            return ServiceError.Unauthorized("Authentication required.");
        }

        userId = currentUser.UserId;
        return null;
    }

    private ServiceError? GetReadPermissionError(string resourceType, out long userId)
    {
        var authenticationError = GetAuthenticationError(out userId);
        if (authenticationError != null) return authenticationError;
        if (!CanRead(resourceType))
            return ServiceError.Forbidden();
        return null;
    }

    private ServiceError? GetActionPermissionError(
        string resourceType,
        long actionBit,
        out long userId)
    {
        var authenticationError = GetAuthenticationError(out userId);
        if (authenticationError != null) return authenticationError;
        if (!currentUser.HasPermission($"{resourceType}:{actionBit}"))
            return ServiceError.Forbidden();
        return null;
    }

    private bool CanRead(string resourceType) =>
        currentUser.HasPermission($"{PermissionResource(resourceType)}:1");

    private static string PermissionResource(string resourceType) => resourceType switch
    {
        "newsletter-subscriptions" or "telegram-subscriptions" or "broadcasts" => "notifications",
        _ => resourceType
    };

    private bool CanAccess(JobEntity job) => job.JobType switch
    {
        JobType.Export => CanRead(ExportJobSerializer.Parse(job).ResourceType),
        JobType.Broadcast => currentUser.HasPermission("notifications:1") ||
            currentUser.HasPermission("notifications:4"),
        JobType.Import => CanAccessImport(ImportJobSerializer.Parse(job).ResourceType),
        _ => false
    };

    private bool CanAccessImport(string resourceType) =>
        currentUser.HasPermission($"{resourceType}:1") ||
        currentUser.HasPermission($"{resourceType}:2") ||
        currentUser.HasPermission($"{resourceType}:4");

    private static string? NormalizeSearch(string? search) =>
        string.IsNullOrWhiteSpace(search) ? null : search.Trim();

    private static bool HasBroadcastFilters(BroadcastJobQuery query) =>
        query.JobId.HasValue ||
        query.Status.HasValue ||
        query.IsScheduled.HasValue ||
        query.CreatedAtFrom.HasValue ||
        query.CreatedAtTo.HasValue;

    private static string NormalizeFormat(string? format) =>
        string.IsNullOrWhiteSpace(format) ? "csv" : format.Trim().ToLowerInvariant();

    private static List<long> NormalizeIds(IEnumerable<long> ids) =>
        ids.Distinct().ToList();

    private static List<string> NormalizeStatuses(IEnumerable<string> statuses) =>
        statuses.Where(status => !string.IsNullOrWhiteSpace(status))
            .Select(status => status.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string? ValidateExport(
        string? search,
        string format,
        Timestamp? createdAtFrom,
        Timestamp? createdAtTo) =>
        format is not ("csv" or "xlsx") ? "Only CSV and Excel (.xlsx) exports are supported." :
        search?.Length > 500 ? "Search must not exceed 500 characters." :
        IsAfter(createdAtFrom, createdAtTo) ? "Start date must not be after end date." : null;

    private static (string Message, string Target)? ValidateBroadcast(
        BroadcastChannel channel,
        string subject,
        string content,
        int recipientCount) =>
        string.IsNullOrWhiteSpace(subject) ? ("Subject is required.", "subject") :
        subject.Length > 500 ? ("Subject must not exceed 500 characters.", "subject") :
        subject.Contains('\r') || subject.Contains('\n')
            ? ("Subject must not contain line breaks.", "subject") :
        string.IsNullOrWhiteSpace(content) ? ("Content is required.", "content") :
        channel == BroadcastChannel.Telegram && subject.Trim().Length + content.Trim().Length + 2 > 4096
            ? ("Telegram message must not exceed 4096 characters.", "content") :
        content.Length > 500_000 ? ("Content must not exceed 500,000 characters.", "content") :
        recipientCount <= 0 ? ("At least one recipient is required.", "recipients") :
        recipientCount > 500 ? ("A broadcast supports at most 500 recipients.", "recipients") :
        null;

    private static bool IsAfter(Timestamp? from, Timestamp? to) =>
        from != null && to != null &&
        (from.Seconds > to.Seconds || from.Seconds == to.Seconds && from.Nanos > to.Nanos);

    private static ServiceResult<JobRecord> InvalidExport(string message) =>
        ServiceResult<JobRecord>.Failure(
            ServiceError.Validation(message, "request", "invalid_export_request"));

    private static ServiceResult<JobRecord> InvalidBroadcast(string message, string target) =>
        ServiceResult<JobRecord>.Failure(
            ServiceError.Validation(message, target, "invalid_broadcast_request"));

    private static ServiceResult<BroadcastPreviewResult> InvalidBroadcastPreview(
        string message,
        string target) =>
        ServiceResult<BroadcastPreviewResult>.Failure(
            ServiceError.Validation(message, target, "invalid_broadcast_request"));

    private static ServiceResult<BroadcastCatalog> InvalidBroadcastCatalog(
        string message,
        string target,
        string code) =>
        ServiceResult<BroadcastCatalog>.Failure(
            ServiceError.Validation(message, target, code));

    private static bool TryParseBroadcastChannel(
        string value,
        out BroadcastChannel channel) =>
        System.Enum.TryParse(value?.Trim(), ignoreCase: true, out channel);

    private static bool TryNormalizeRecipient(
        BroadcastChannel channel,
        string value,
        out string address)
    {
        var trimmed = value.Trim();
        if (channel == BroadcastChannel.Telegram)
        {
            if (!long.TryParse(
                    trimmed,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var telegramUserId) || telegramUserId <= 0)
            {
                address = string.Empty;
                return false;
            }

            address = telegramUserId.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (channel != BroadcastChannel.Email)
        {
            address = trimmed;
            return trimmed.Length is > 0 and <= 500;
        }

        if (trimmed.Length is 0 or > 320 ||
            !MailAddress.TryCreate(trimmed, out var parsed) ||
            !string.Equals(parsed.Address, trimmed, StringComparison.OrdinalIgnoreCase))
        {
            address = string.Empty;
            return false;
        }

        address = parsed.Address.ToLowerInvariant();
        return true;
    }

    private static bool TryParseJobId(string value, out long jobId) =>
        long.TryParse(value, out jobId) && jobId > 0;

    private static bool CanDeleteBroadcast(JobEntity job) =>
        job.Status is JobStatus.Completed or JobStatus.Failed or JobStatus.Cancelled;

    private static string ContentType(string format) => format == "xlsx"
        ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
        : "text/csv";

    private static JobRecord ToResponse(JobEntity job)
    {
        var (resourceType, format) = job.JobType switch
        {
            JobType.Export => ExportMetadata(job),
            JobType.Broadcast => BroadcastMetadata(job),
            JobType.Import => ImportMetadata(job),
            _ => throw new InvalidOperationException("Unsupported job type.")
        };

        return new JobRecord
        {
            Id = job.Id.ToString(),
            JobType = job.JobType.ToString(),
            ResourceType = resourceType,
            Format = format,
            Status = job.Status.ToString(),
            RowsWritten = job.Progress,
            Attempts = job.Attempts,
            FileName = job.FileName ?? string.Empty,
            FileSize = job.FileSize ?? 0,
            Error = job.Error ?? string.Empty,
            ResultJson = job.ResultJson ?? string.Empty,
            CreatedAt = ToTimestamp(job.CreatedAt),
            ScheduledAt = job.ScheduledAt.HasValue ? ToTimestamp(job.ScheduledAt.Value) : null,
            StartedAt = job.StartedAt.HasValue ? ToTimestamp(job.StartedAt.Value) : null,
            CompletedAt = job.CompletedAt.HasValue ? ToTimestamp(job.CompletedAt.Value) : null
        };
    }

    private static (string ResourceType, string Format) ExportMetadata(JobEntity job)
    {
        var export = ExportJobSerializer.Parse(job);
        return (export.ResourceType, export.Format);
    }

    private static (string ResourceType, string Format) BroadcastMetadata(JobEntity job)
    {
        var broadcast = BroadcastJobSerializer.Parse(job);
        return ("broadcasts", broadcast.Channel.ToString().ToLowerInvariant());
    }

    private static (string ResourceType, string Format) ImportMetadata(JobEntity job)
    {
        var import = ImportJobSerializer.Parse(job);
        return (import.ResourceType, import.Format);
    }

    private static Timestamp ToTimestamp(DateTime value) =>
        Timestamp.FromDateTime(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static string EncodeBroadcastCursor(JobEntity job) =>
        CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = job.CreatedAt.Ticks,
            LastId = job.Id
        });

    private static BroadcastRecord ToBroadcastRecord(JobEntity job) =>
        ToBroadcastRecord(job, BroadcastJobSerializer.Parse(job));

    private static BroadcastRecord ToBroadcastRecord(
        JobEntity job,
        CreateBroadcastJob broadcast)
    {
        var result = BroadcastJobSerializer.ParseResult(job.ResultJson);
        return new BroadcastRecord
        {
            Id = job.Id.ToString(),
            Channel = broadcast.Channel.ToString().ToLowerInvariant(),
            Subject = broadcast.SubjectTemplate,
            RecipientCount = broadcast.Recipients.Count,
            RequestedBy = job.RequestedBy,
            Status = job.Status.ToString(),
            RowsWritten = job.Progress,
            Attempts = job.Attempts,
            Error = job.Error ?? string.Empty,
            ResultJson = job.ResultJson ?? string.Empty,
            ScheduledAt = job.ScheduledAt.HasValue ? ToTimestamp(job.ScheduledAt.Value) : null,
            CreatedAt = ToTimestamp(job.CreatedAt),
            StartedAt = job.StartedAt.HasValue ? ToTimestamp(job.StartedAt.Value) : null,
            CompletedAt = job.CompletedAt.HasValue ? ToTimestamp(job.CompletedAt.Value) : null,
            Succeeded = result?.Succeeded ?? 0,
            Failed = result?.Failed ?? 0
        };
    }

    private static BroadcastJobNotification ToBroadcastNotification(JobEntity job)
    {
        var broadcast = BroadcastJobSerializer.Parse(job);
        var result = BroadcastJobSerializer.ParseResult(job.ResultJson);
        return new BroadcastJobNotification(
            job.Id,
            job.RequestedBy,
            job.Status,
            broadcast.Channel.ToString().ToLowerInvariant(),
            broadcast.SubjectTemplate,
            broadcast.Recipients.Count,
            job.Progress,
            job.Attempts,
            job.Error,
            job.ResultJson,
            job.ScheduledAt,
            job.CreatedAt,
            job.UpdatedAt,
            job.StartedAt,
            job.CompletedAt,
            result?.Succeeded ?? 0,
            result?.Failed ?? 0);
    }

    private static bool TryGetScheduledAt(
        Timestamp? value,
        DateTime now,
        out DateTime? scheduledAt,
        out string error)
    {
        scheduledAt = null;
        error = string.Empty;
        if (value == null) return true;

        try
        {
            scheduledAt = value.ToDateTime();
        }
        catch (Exception exception) when (
            exception is ArgumentOutOfRangeException or InvalidOperationException)
        {
            error = "Scheduled time is invalid.";
            return false;
        }

        if (scheduledAt <= now)
        {
            error = "Scheduled time must be in the future.";
            scheduledAt = null;
            return false;
        }

        return true;
    }

    private sealed record AuthorizedExport(JobEntity Job, CreateExportJob Request);
}
