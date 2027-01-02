using System.Collections.Concurrent;
using System.Net.Mail;
using Contracts.Common;
using Contracts.Events;
using Contracts.Protos.Notification;
using Contracts.Results;
using Notification.Application.Interfaces;
using Notification.Domain.Entities;
using Notification.Domain.Interfaces;
using Notification.Infrastructure.Messaging;
using Notification.Infrastructure.Sinks;
using Elasticsearch;
using Microsoft.EntityFrameworkCore;

namespace Notification.Application.Services;

public class NewsletterApplicationService(
    INotificationUnitOfWork unitOfWork,
    INewsletterSubscriptionSearchService searchService,
    INotificationMailPublisher mail,
    NewsletterLinks links)
    : INewsletterApplicationService
{
    public async Task<ServiceResult<NewsletterSubscriptionResult>> SubscribeAsync(
        NewsletterSubscription request,
        CancellationToken ct = default)
    {
        if (!TryNormalizeEmail(request.Email, out var canonicalEmail))
            return ServiceResult<NewsletterSubscriptionResult>.Failure(
                ServiceError.Validation(
                    "A valid email address is required.", "email", "invalid_email"));

        var existing = await unitOfWork.NewsletterSubscriptions
            .GetByEmailAsync(canonicalEmail, ct);

        if (existing is { IsActive: true })
        {
            return ServiceResult<NewsletterSubscriptionResult>.Success(new NewsletterSubscriptionResult
            {
                Success = true,
                AlreadySubscribed = true,
                SubscribedAt = existing.SubscribedAt.ToString("O")
            });
        }

        // Nobody can be put on the list by somebody else, and nobody can fill a stranger's mailbox with these mails.
        if (RecentConfirmations.TryAdd(canonicalEmail, DateTime.UtcNow))
        {
            ForgetOldConfirmations();
            try
            {
                await mail.PublishAsync(new MailEvent(
                    Guid.NewGuid().ToString("N"), MailEventActions.ConfirmNewsletter, canonicalEmail, string.Empty,
                    DateTime.UtcNow, new ConfirmNewsletterMailData(links.ConfirmUrl(canonicalEmail))), ct);
            }
            catch
            {
                RecentConfirmations.TryRemove(canonicalEmail, out _);
                throw;
            }
        }
        return ServiceResult<NewsletterSubscriptionResult>.Success(new NewsletterSubscriptionResult
        {
            Success = true,
            ConfirmationSent = true
        });
    }

    private static readonly ConcurrentDictionary<string, DateTime> RecentConfirmations = new();

    private static void ForgetOldConfirmations()
    {
        var old = DateTime.UtcNow.AddMinutes(-5);
        foreach (var (email, sentAt) in RecentConfirmations)
            if (sentAt < old) RecentConfirmations.TryRemove(email, out _);
    }

    public async Task<ServiceResult<NewsletterLinkResult>> ConfirmAsync(
        NewsletterLink request, CancellationToken ct = default)
    {
        if (links.ReadConfirmation(request.Token) is not { } email) return InvalidLink();
        await SetActiveAsync(email, true, ct);
        return LinkUsed(email);
    }

    public async Task<ServiceResult<NewsletterLinkResult>> UnsubscribeAsync(
        NewsletterLink request, CancellationToken ct = default)
    {
        if (links.ReadUnsubscription(request.Token) is not { } email) return InvalidLink();
        // Also for an address that is not on the list: a broadcast can have other recipients too.
        await SetActiveAsync(email, false, ct);
        return LinkUsed(email);
    }

    public async Task<ServiceResult<NewsletterActionResult>> UnsubscribeOwnAsync(
        string? confirmedEmail, CancellationToken ct = default)
    {
        if (!TryNormalizeEmail(confirmedEmail ?? string.Empty, out var email))
            return ServiceResult<NewsletterActionResult>.Failure(ServiceError.FailedPrecondition(
                "Confirm your e-mail address first, or use the link in the newsletter.", "email_not_confirmed"));
        await SetActiveAsync(email, false, ct);
        return ServiceResult<NewsletterActionResult>.Success(new NewsletterActionResult { Success = true });
    }

    private async Task SetActiveAsync(string email, bool active, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var subscription = await unitOfWork.NewsletterSubscriptions.GetByEmailAsync(email, ct);
        // An old link must not change the date of the subscription.
        if (subscription?.IsActive == active) return;
        if (subscription == null)
            await unitOfWork.NewsletterSubscriptions.AddAsync(subscription = new NewsletterSubscriptionEntity
            {
                Email = email, SubscribedAt = now, CreatedAt = now
            }, ct);
        subscription.IsActive = active;
        if (active) subscription.SubscribedAt = now;
        subscription.UnsubscribedAt = active ? null : now;
        subscription.UpdatedAt = now;
        await unitOfWork.SaveChangesAsync(ct);
    }

    private static ServiceResult<NewsletterLinkResult> InvalidLink() => ServiceResult<NewsletterLinkResult>.Failure(
        ServiceError.Validation("The link is invalid or has expired.", "token", "invalid_newsletter_link"));

    private static ServiceResult<NewsletterLinkResult> LinkUsed(string email) =>
        ServiceResult<NewsletterLinkResult>.Success(new NewsletterLinkResult { Success = true, Email = email });

    public async Task<ServiceResult<MyNewsletterStatus>> GetStatusAsync(
        string? email,
        CancellationToken ct = default)
    {
        if (!TryNormalizeEmail(email ?? string.Empty, out var canonicalEmail))
            return ServiceResult<MyNewsletterStatus>.Failure(ServiceError.Unauthorized());

        var subscription = await unitOfWork.NewsletterSubscriptions.GetByEmailAsync(canonicalEmail, ct);
        return ServiceResult<MyNewsletterStatus>.Success(new MyNewsletterStatus
        {
            IsSubscribed = subscription?.IsActive == true,
            SubscribedAt = subscription?.SubscribedAt.ToString("O") ?? string.Empty,
            UnsubscribedAt = subscription?.UnsubscribedAt?.ToString("O") ?? string.Empty
        });
    }

    public async Task<ServiceResult<SubscriberCatalog>> ListAsync(
        SubscriberParams request,
        CancellationToken ct = default)
    {
        if (!string.IsNullOrEmpty(request.After) && !string.IsNullOrEmpty(request.Before))
            return ServiceResult<SubscriberCatalog>.Failure(
                ServiceError.Validation(
                    "Use either before or after, not both.", "before", "invalid_cursor"));

        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor))
            return ServiceResult<SubscriberCatalog>.Failure(
                ServiceError.Validation(
                    "Invalid pagination cursor.", "before", "invalid_cursor"));

        request = request.Clone();
        request.Limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);

        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        var fetchedRecords = HasFilters(request)
            ? await SearchSubscriptionsAsync(request, ct)
            : await ListSubscriptionsFromDatabaseAsync(request, ct);

        static string EncodeCursor(NewsletterSubscriptionEntity subscription) =>
            CursorHelper.Encode(new CursorPayload
            {
                CreatedAtTicks = subscription.SubscribedAt.Ticks,
                LastId = subscription.Id
            });

        var page = CursorPagination.ProcessPage(
            fetchedRecords,
            request.Limit,
            hasAfter,
            hasBefore,
            EncodeCursor,
            reverse: hasBefore);

        var response = new SubscriberCatalog
        {
            Before = page.BeforeCursor ?? string.Empty,
            After = page.AfterCursor ?? string.Empty
        };
        response.Subscribers.AddRange(page.Items.Select(ToProfile));
        return ServiceResult<SubscriberCatalog>.Success(response);
    }

    private async Task<List<NewsletterSubscriptionEntity>> SearchSubscriptionsAsync(
        SubscriberParams request,
        CancellationToken cancellationToken)
    {
        var sortOrder = !string.IsNullOrEmpty(request.Before) ? "asc" : "desc";
        var searchResult = await searchService.SearchAsync(
            new
            {
                size = request.Limit + 1,
                sort = new object[]
                {
                    new { subscribedAt = sortOrder },
                    new { id = sortOrder }
                },
                query = BuildQuery(request)
            },
            cancellationToken: cancellationToken);
        var ids = searchResult.Ids.ToList();
        var subscriptionsById = await unitOfWork.NewsletterSubscriptions.Query()
            .AsNoTracking()
            .Where(subscription => ids.Contains(subscription.Id))
            .ToDictionaryAsync(subscription => subscription.Id, cancellationToken);

        return ids
            .Where(subscriptionsById.ContainsKey)
            .Select(id => subscriptionsById[id])
            .ToList();
    }

    private async Task<List<NewsletterSubscriptionEntity>>
        ListSubscriptionsFromDatabaseAsync(
            SubscriberParams request,
            CancellationToken cancellationToken)
    {
        var query = unitOfWork.NewsletterSubscriptions.Query().AsNoTracking();
        var cursor = !string.IsNullOrEmpty(request.After)
            ? request.After
            : request.Before;

        if (!string.IsNullOrEmpty(cursor))
        {
            var payload = CursorHelper.Decode<CursorPayload>(cursor);
            var subscribedAt = new DateTime(
                payload.CreatedAtTicks,
                DateTimeKind.Utc);

            query = !string.IsNullOrEmpty(request.After)
                ? query.Where(subscription =>
                    subscription.SubscribedAt < subscribedAt ||
                    subscription.SubscribedAt == subscribedAt &&
                    subscription.Id < payload.LastId)
                : query.Where(subscription =>
                    subscription.SubscribedAt > subscribedAt ||
                    subscription.SubscribedAt == subscribedAt &&
                    subscription.Id > payload.LastId);
        }

        return !string.IsNullOrEmpty(request.Before)
            ? await query
                .OrderBy(subscription => subscription.SubscribedAt)
                .ThenBy(subscription => subscription.Id)
                .Take(request.Limit + 1)
                .ToListAsync(cancellationToken)
            : await query
                .OrderByDescending(subscription => subscription.SubscribedAt)
                .ThenByDescending(subscription => subscription.Id)
                .Take(request.Limit + 1)
                .ToListAsync(cancellationToken);
    }

    private static bool HasFilters(SubscriberParams request) =>
        !string.IsNullOrWhiteSpace(request.Search) ||
        request.HasIsActive ||
        request.SubscribedAtFrom != null ||
        request.SubscribedAtTo != null;

    private static Dictionary<string, object?> BuildQuery(SubscriberParams request)
    {
        var must = new List<object>();
        var filter = new List<object>();

        var cursorQuery = BuildCursorQuery(request.Before, request.After);
        if (!cursorQuery.ContainsKey("match_all"))
            must.Add(cursorQuery);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = EscapeWildcard(request.Search.Trim());
            must.Add(ElasticsearchQuery.Wildcard(
                "emailSearch",
                $"*{search}*",
                caseInsensitive: true));
        }

        if (request.HasIsActive)
            filter.Add(ElasticsearchQuery.Term("isActive", request.IsActive));
        if (request.SubscribedAtFrom != null || request.SubscribedAtTo != null)
        {
            filter.Add(ElasticsearchQuery.Range(
                "subscribedAt",
                gte: request.SubscribedAtFrom?.ToDateTime(),
                lte: request.SubscribedAtTo?.ToDateTime()));
        }

        return must.Count == 0 && filter.Count == 0
            ? ElasticsearchQuery.MatchAll()
            : ElasticsearchQuery.Bool(must: must, filter: filter);
    }

    private static Dictionary<string, object?> BuildCursorQuery(
        string? before,
        string? after)
    {
        var cursor = !string.IsNullOrEmpty(after) ? after : before;
        if (string.IsNullOrEmpty(cursor))
            return ElasticsearchQuery.MatchAll();

        var payload = CursorHelper.Decode<CursorPayload>(cursor);
        var subscribedAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);
        var isAfter = !string.IsNullOrEmpty(after);

        return ElasticsearchQuery.Should(
            ElasticsearchQuery.Range(
                "subscribedAt",
                gt: isAfter ? null : subscribedAt,
                lt: isAfter ? subscribedAt : null),
            ElasticsearchQuery.Filter(
                ElasticsearchQuery.Term("subscribedAt", subscribedAt),
                ElasticsearchQuery.Range(
                    "id",
                    gt: isAfter ? null : payload.LastId,
                    lt: isAfter ? payload.LastId : null)));
    }

    private static string EscapeWildcard(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("*", "\\*", StringComparison.Ordinal)
        .Replace("?", "\\?", StringComparison.Ordinal);

    public async Task<ServiceResult<NewsletterActionResult>> DeactivateAsync(
        SubscriberLookup request,
        CancellationToken ct = default)
    {
        var subscription = await unitOfWork.NewsletterSubscriptions.GetByIdAsync(request.Id, ct);
        if (subscription == null)
            return ServiceResult<NewsletterActionResult>.Failure(
                ServiceError.NotFound(
                    "Newsletter subscription not found.", "newsletter_subscription_not_found"));

        if (subscription.IsActive)
        {
            var now = DateTime.UtcNow;
            subscription.IsActive = false;
            subscription.UnsubscribedAt = now;
            subscription.UpdatedAt = now;
            await unitOfWork.SaveChangesAsync(ct);
        }

        return ServiceResult<NewsletterActionResult>.Success(new NewsletterActionResult
        {
            Success = true
        });
    }

    public async Task<ServiceResult<NewsletterActionResult>> DeleteAsync(
        SubscriberLookup request,
        CancellationToken ct = default)
    {
        var subscription = await unitOfWork.NewsletterSubscriptions.GetByIdAsync(request.Id, ct);
        if (subscription == null)
            return ServiceResult<NewsletterActionResult>.Failure(
                ServiceError.NotFound(
                    "Newsletter subscription not found.", "newsletter_subscription_not_found"));

        await unitOfWork.NewsletterSubscriptions.DeleteAsync(subscription, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult<NewsletterActionResult>.Success(new NewsletterActionResult
        {
            Success = true
        });
    }

    public async Task<ServiceResult<SubscriptionBatchDeletionResult>> DeleteManyAsync(
        SubscriptionBatchDeletion request,
        CancellationToken ct = default)
    {
        var ids = request.Ids.Where(id => id > 0).Distinct().ToArray();
        var subscriptions = await unitOfWork.NewsletterSubscriptions.Query()
            .Where(subscription => ids.Contains(subscription.Id))
            .ToListAsync(ct);

        foreach (var subscription in subscriptions)
            await unitOfWork.NewsletterSubscriptions.DeleteAsync(subscription, ct);

        if (subscriptions.Count > 0)
            await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<SubscriptionBatchDeletionResult>.Success(
            new SubscriptionBatchDeletionResult { DeletedCount = subscriptions.Count });
    }

    private static SubscriberProfile ToProfile(NewsletterSubscriptionEntity subscription) => new()
    {
        Id = subscription.Id,
        Email = subscription.Email,
        IsActive = subscription.IsActive,
        SubscribedAt = subscription.SubscribedAt.ToString("O"),
        UnsubscribedAt = subscription.UnsubscribedAt?.ToString("O") ?? string.Empty,
        CreatedAt = subscription.CreatedAt.ToString("O"),
        UpdatedAt = subscription.UpdatedAt.ToString("O")
    };

    private static bool TryDecodeCursor(string cursor)
    {
        try
        {
            CursorHelper.Decode<CursorPayload>(cursor);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool TryNormalizeEmail(string email, out string canonicalEmail)
    {
        var trimmed = email.Trim();
        if (trimmed.Length is 0 or > 320 ||
            !MailAddress.TryCreate(trimmed, out var parsed) ||
            !string.Equals(parsed.Address, trimmed, StringComparison.OrdinalIgnoreCase))
        {
            canonicalEmail = string.Empty;
            return false;
        }

        canonicalEmail = parsed.Address.ToLowerInvariant();
        return true;
    }
}

