using Contracts.Common;
using Contracts.Protos.Notification;
using Contracts.Results;
using Notification.Application.Interfaces;
using Notification.Application.Models;
using Notification.Domain.Entities;
using Notification.Domain.Interfaces;
using Notification.Infrastructure.Sinks;
using Elasticsearch;
using Microsoft.EntityFrameworkCore;

namespace Notification.Application.Services;

public class TelegramApplicationService(
    INotificationUnitOfWork unitOfWork,
    ITelegramSubscriptionSearchService searchService,
    IExportRelationResolver relations)
    : ITelegramApplicationService
{
    private const int ConnectTokenLifetimeMinutes = 15;

    public async Task<ServiceResult<ConnectTokenChallenge>> GenerateConnectTokenAsync(
        TelegramConnectTarget request,
        string botUsername,
        CancellationToken ct = default)
    {
        if (request.UserId <= 0)
            return ServiceResult<ConnectTokenChallenge>.Failure(ServiceError.Unauthorized());

        var normalizedBotUsername = NormalizeBotUsername(botUsername);
        if (normalizedBotUsername.Length == 0)
        {
            return ServiceResult<ConnectTokenChallenge>.Failure(
                ServiceError.FailedPrecondition(
                    "Telegram bot username is not configured.",
                    "telegram_bot_not_configured"));
        }

        var now = DateTime.UtcNow;
        await unitOfWork.TelegramConnectTokens.RevokeAvailableByUserIdAsync(
            request.UserId,
            now,
            ct);

        var rawToken = TokenHelper.GenerateToken();
        var connectToken = new TelegramConnectTokenEntity
        {
            UserId = request.UserId,
            TokenHash = TokenHelper.HashToken(rawToken),
            ExpiresAt = now.AddMinutes(ConnectTokenLifetimeMinutes),
            CreatedAt = now
        };

        await unitOfWork.TelegramConnectTokens.AddAsync(connectToken, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult<ConnectTokenChallenge>.Success(new ConnectTokenChallenge
        {
            Token = rawToken,
            ExpiresAt = connectToken.ExpiresAt.ToString("O"),
            BotUsername = normalizedBotUsername,
            ConnectUrl = $"https://t.me/{normalizedBotUsername}?start={rawToken}"
        });
    }

    public async Task<ServiceResult<TelegramAccountDetail>> GetAccountAsync(
        TelegramAccountTarget request,
        CancellationToken ct = default)
    {
        if (request.UserId <= 0)
        {
            return ServiceResult<TelegramAccountDetail>.Failure(
                ServiceError.Validation(
                    "User ID must be positive.",
                    "userId",
                    "invalid_user_id"));
        }

        var subscription = await unitOfWork.TelegramSubscriptions.GetByUserIdAsync(
            request.UserId,
            ct);
        if (subscription == null)
        {
            return ServiceResult<TelegramAccountDetail>.Success(new TelegramAccountDetail
            {
                IsConnected = false,
                IsActive = false
            });
        }

        return ServiceResult<TelegramAccountDetail>.Success(new TelegramAccountDetail
        {
            IsConnected = subscription.IsActive,
            IsActive = subscription.IsActive,
            TelegramUserId = subscription.TelegramUserId,
            TelegramUsername = subscription.TelegramUsername ?? string.Empty,
            FirstName = subscription.FirstName ?? string.Empty,
            ConnectedAt = subscription.SubscribedAt.ToString("O"),
            SubscribedAt = subscription.SubscribedAt.ToString("O"),
            UnsubscribedAt = subscription.UnsubscribedAt?.ToString("O") ?? string.Empty
        });
    }

    public async Task<ServiceResult<DisconnectTelegramResult>> DisconnectAsync(
        TelegramAccountTarget request,
        CancellationToken ct = default)
    {
        if (request.UserId <= 0)
        {
            return ServiceResult<DisconnectTelegramResult>.Failure(
                ServiceError.Validation(
                    "User ID must be positive.",
                    "userId",
                    "invalid_user_id"));
        }

        var subscription = await unitOfWork.TelegramSubscriptions.GetByUserIdAsync(
            request.UserId,
            ct);
        if (subscription is { IsActive: true })
        {
            Deactivate(subscription, DateTime.UtcNow);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return ServiceResult<DisconnectTelegramResult>.Success(
            new DisconnectTelegramResult { Success = true });
    }

    public Task<ServiceResult<TelegramSubscriptionChange>> SubscribeAsync(
        TelegramSubscriberRegistration request,
        CancellationToken cancellationToken = default) =>
        SubscribeCoreAsync(request, cancellationToken);

    public async Task<ServiceResult<TelegramSubscriptionChange>> UnsubscribeAsync(
        long telegramUserId,
        CancellationToken ct = default)
    {
        var validationError = ValidateTelegramUserId(telegramUserId);
        if (validationError != null)
            return ServiceResult<TelegramSubscriptionChange>.Failure(validationError);

        var subscription = await unitOfWork.TelegramSubscriptions.GetByTelegramUserIdAsync(
            telegramUserId,
            ct);
        var now = DateTime.UtcNow;
        if (subscription is { IsActive: true })
        {
            Deactivate(subscription, now);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return ServiceResult<TelegramSubscriptionChange>.Success(
            new TelegramSubscriptionChange(
                subscription?.Id ?? 0,
                false,
                subscription?.SubscribedAt ?? now,
                subscription?.UserId,
                false,
                false));
    }

    public async Task<ServiceResult<TelegramSubscriberCatalog>> ListAsync(
        SubscriberParams request,
        CancellationToken ct = default)
    {
        if (!string.IsNullOrEmpty(request.After) && !string.IsNullOrEmpty(request.Before))
        {
            return ServiceResult<TelegramSubscriberCatalog>.Failure(
                ServiceError.Validation(
                    "Use either before or after, not both.",
                    "before",
                    "invalid_cursor"));
        }

        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor))
        {
            return ServiceResult<TelegramSubscriberCatalog>.Failure(
                ServiceError.Validation(
                    "Invalid pagination cursor.",
                    "before",
                    "invalid_cursor"));
        }

        request = request.Clone();
        request.Limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);
        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        var fetchedRecords = HasFilters(request)
            ? await SearchSubscriptionsAsync(request, ct)
            : await ListSubscriptionsFromDatabaseAsync(request, ct);

        static string EncodeCursor(TelegramSubscriptionEntity subscription) =>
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
        var subscribers = page.Items.Select(ToProfile).ToArray();
        try
        {
            var userNames = await relations.GetUserNamesAsync(
                subscribers.Select(subscriber => subscriber.UserId),
                ct);
            foreach (var subscriber in subscribers)
            {
                if (userNames.TryGetValue(subscriber.UserId, out var userName))
                    subscriber.UserName = userName;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return ServiceResult<TelegramSubscriberCatalog>.Failure(
                ServiceError.Internal(
                    "Unable to resolve subscription user names.",
                    "subscription_user_lookup_failed"));
        }

        var response = new TelegramSubscriberCatalog
        {
            Before = page.BeforeCursor ?? string.Empty,
            After = page.AfterCursor ?? string.Empty
        };
        response.Subscribers.AddRange(subscribers);
        return ServiceResult<TelegramSubscriberCatalog>.Success(response);
    }

    private async Task<List<TelegramSubscriptionEntity>> SearchSubscriptionsAsync(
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
        var subscriptionsById = await unitOfWork.TelegramSubscriptions.Query()
            .AsNoTracking()
            .Where(subscription => ids.Contains(subscription.Id))
            .ToDictionaryAsync(subscription => subscription.Id, cancellationToken);

        return ids
            .Where(subscriptionsById.ContainsKey)
            .Select(id => subscriptionsById[id])
            .ToList();
    }

    private async Task<List<TelegramSubscriptionEntity>>
        ListSubscriptionsFromDatabaseAsync(
            SubscriberParams request,
            CancellationToken cancellationToken)
    {
        var query = unitOfWork.TelegramSubscriptions.Query().AsNoTracking();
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
            var search = request.Search.Trim();
            var escapedSearch = EscapeWildcard(search);
            var alternatives = new List<object>
            {
                ElasticsearchQuery.Wildcard(
                    "telegramUsernameSearch",
                    $"*{escapedSearch}*",
                    caseInsensitive: true),
                ElasticsearchQuery.Wildcard(
                    "firstNameSearch",
                    $"*{escapedSearch}*",
                    caseInsensitive: true),
                ElasticsearchQuery.Wildcard(
                    "lastNameSearch",
                    $"*{escapedSearch}*",
                    caseInsensitive: true)
            };
            if (long.TryParse(search, out var numericSearch))
            {
                alternatives.Add(ElasticsearchQuery.Term("telegramUserId", numericSearch));
                alternatives.Add(ElasticsearchQuery.Term("userId", numericSearch));
            }

            must.Add(ElasticsearchQuery.Bool(
                should: alternatives,
                minimumShouldMatch: 1));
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

    public async Task<ServiceResult<TelegramSubscriptionActionResult>> DeactivateAsync(
        SubscriberLookup request,
        CancellationToken ct = default)
    {
        var subscription = await unitOfWork.TelegramSubscriptions.GetByIdAsync(request.Id, ct);
        if (subscription == null)
        {
            return ServiceResult<TelegramSubscriptionActionResult>.Failure(
                ServiceError.NotFound(
                    "Telegram subscription not found.",
                    "telegram_subscription_not_found"));
        }

        if (subscription.IsActive)
        {
            Deactivate(subscription, DateTime.UtcNow);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return ServiceResult<TelegramSubscriptionActionResult>.Success(
            new TelegramSubscriptionActionResult { Success = true });
    }

    public async Task<ServiceResult<TelegramSubscriptionActionResult>> DeleteAsync(
        SubscriberLookup request,
        CancellationToken ct = default)
    {
        var subscription = await unitOfWork.TelegramSubscriptions.GetByIdAsync(request.Id, ct);
        if (subscription == null)
        {
            return ServiceResult<TelegramSubscriptionActionResult>.Failure(
                ServiceError.NotFound(
                    "Telegram subscription not found.",
                    "telegram_subscription_not_found"));
        }

        await unitOfWork.TelegramSubscriptions.DeleteAsync(subscription, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult<TelegramSubscriptionActionResult>.Success(
            new TelegramSubscriptionActionResult { Success = true });
    }

    public async Task<ServiceResult<SubscriptionBatchDeletionResult>> DeleteManyAsync(
        SubscriptionBatchDeletion request,
        CancellationToken ct = default)
    {
        var ids = request.Ids.Where(id => id > 0).Distinct().ToArray();
        var subscriptions = await unitOfWork.TelegramSubscriptions.Query()
            .Where(subscription => ids.Contains(subscription.Id))
            .ToListAsync(ct);

        foreach (var subscription in subscriptions)
            await unitOfWork.TelegramSubscriptions.DeleteAsync(subscription, ct);

        if (subscriptions.Count > 0)
            await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<SubscriptionBatchDeletionResult>.Success(
            new SubscriptionBatchDeletionResult { DeletedCount = subscriptions.Count });
    }

    public async Task DeactivateByTelegramUserIdAsync(
        long telegramUserId,
        CancellationToken ct = default)
    {
        if (telegramUserId <= 0) return;

        var subscription = await unitOfWork.TelegramSubscriptions.GetByTelegramUserIdAsync(
            telegramUserId,
            ct);
        if (subscription is not { IsActive: true }) return;

        Deactivate(subscription, DateTime.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<ServiceResult<TelegramSubscriptionChange>> SubscribeCoreAsync(
        TelegramSubscriberRegistration request,
        CancellationToken ct)
    {
        var validationError = ValidateTelegramUserId(request.TelegramUserId);
        if (validationError != null)
            return ServiceResult<TelegramSubscriptionChange>.Failure(validationError);

        var now = DateTime.UtcNow;
        TelegramConnectTokenEntity? connectToken = null;
        var connectTokenInvalid = false;
        if (!string.IsNullOrWhiteSpace(request.ConnectToken))
        {
            if (!TryHashToken(request.ConnectToken, out var tokenHash))
            {
                connectTokenInvalid = true;
            }
            else
            {
                connectToken = await unitOfWork.TelegramConnectTokens
                    .GetAvailableByTokenHashAsync(tokenHash, now, ct);
                connectTokenInvalid = connectToken == null;
            }
        }
        var transactionStarted = connectToken != null;
        if (transactionStarted) await unitOfWork.BeginTransactionAsync(ct);

        try
        {
            if (connectToken != null &&
                !await unitOfWork.TelegramConnectTokens.MarkUsedIfAvailableAsync(
                    connectToken.Id,
                    now,
                    ct))
            {
                await unitOfWork.RollbackTransactionAsync(ct);
                transactionStarted = false;
                return ServiceResult<TelegramSubscriptionChange>.Failure(
                    ServiceError.Unauthorized(
                        "Invalid or expired Telegram connect token.",
                        "invalid_connect_token"));
            }

            var subscription = await unitOfWork.TelegramSubscriptions
                .GetByTelegramUserIdAsync(request.TelegramUserId, ct);
            var alreadySubscribed = subscription is { IsActive: true };

            if (connectToken != null)
            {
                var linkedSubscription = await unitOfWork.TelegramSubscriptions
                    .GetByUserIdAsync(connectToken.UserId, ct);
                if (linkedSubscription != null && linkedSubscription.Id != subscription?.Id)
                {
                    linkedSubscription.UserId = null;
                    linkedSubscription.UpdatedAt = now;
                    await unitOfWork.SaveChangesAsync(ct);
                }
            }

            if (subscription == null)
            {
                subscription = new TelegramSubscriptionEntity
                {
                    UserId = connectToken?.UserId,
                    TelegramUserId = request.TelegramUserId,
                    TelegramUsername = NormalizeOptional(request.TelegramUsername, 100, trimAt: true),
                    FirstName = NormalizeOptional(request.FirstName, 150),
                    LastName = NormalizeOptional(request.LastName, 150),
                    LanguageCode = NormalizeOptional(request.LanguageCode, 20),
                    IsActive = true,
                    SubscribedAt = now,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                await unitOfWork.TelegramSubscriptions.AddAsync(subscription, ct);
            }
            else
            {
                subscription.UserId = connectToken?.UserId ?? subscription.UserId;
                subscription.TelegramUserId = request.TelegramUserId;
                subscription.TelegramUsername = NormalizeOptional(
                    request.TelegramUsername,
                    100,
                    trimAt: true);
                subscription.FirstName = NormalizeOptional(request.FirstName, 150);
                subscription.LastName = NormalizeOptional(request.LastName, 150);
                subscription.LanguageCode = NormalizeOptional(request.LanguageCode, 20);
                subscription.IsActive = true;
                if (!alreadySubscribed) subscription.SubscribedAt = now;
                subscription.UnsubscribedAt = null;
                subscription.UpdatedAt = now;
            }

            await unitOfWork.SaveChangesAsync(ct);
            if (transactionStarted) await unitOfWork.CommitTransactionAsync(ct);

            return ServiceResult<TelegramSubscriptionChange>.Success(
                new TelegramSubscriptionChange(
                    subscription.Id,
                    alreadySubscribed,
                    subscription.SubscribedAt,
                    subscription.UserId,
                    connectToken != null,
                    connectTokenInvalid));
        }
        catch
        {
            if (transactionStarted) await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }

    private static TelegramSubscriberProfile ToProfile(
        TelegramSubscriptionEntity subscription) => new()
    {
        Id = subscription.Id,
        UserId = subscription.UserId ?? 0,
        TelegramUserId = subscription.TelegramUserId,
        TelegramUsername = subscription.TelegramUsername ?? string.Empty,
        FirstName = subscription.FirstName ?? string.Empty,
        LastName = subscription.LastName ?? string.Empty,
        LanguageCode = subscription.LanguageCode ?? string.Empty,
        IsActive = subscription.IsActive,
        SubscribedAt = subscription.SubscribedAt.ToString("O"),
        UnsubscribedAt = subscription.UnsubscribedAt?.ToString("O") ?? string.Empty,
        CreatedAt = subscription.CreatedAt.ToString("O"),
        UpdatedAt = subscription.UpdatedAt.ToString("O")
    };

    private static ServiceError? ValidateTelegramUserId(long telegramUserId) =>
        telegramUserId <= 0
            ? ServiceError.Validation(
                "Telegram user ID must be positive.",
                "telegramUserId",
                "invalid_telegram_user_id")
            : null;

    private static void Deactivate(
        TelegramSubscriptionEntity subscription,
        DateTime now)
    {
        subscription.IsActive = false;
        subscription.UnsubscribedAt = now;
        subscription.UpdatedAt = now;
    }

    private static bool TryHashToken(string token, out string tokenHash)
    {
        try
        {
            var normalized = token.Trim();
            if (normalized.Length != 64)
            {
                tokenHash = string.Empty;
                return false;
            }

            tokenHash = TokenHelper.HashToken(normalized);
            return true;
        }
        catch (FormatException)
        {
            tokenHash = string.Empty;
            return false;
        }
    }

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

    private static string NormalizeBotUsername(string value) =>
        value.Trim().TrimStart('@');

    private static string? NormalizeOptional(
        string? value,
        int maxLength,
        bool trimAt = false)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        var normalized = value.Trim();
        if (trimAt) normalized = normalized.TrimStart('@');
        return normalized.Length <= maxLength ? normalized : normalized[..maxLength];
    }
}
