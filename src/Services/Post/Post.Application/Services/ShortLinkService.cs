using System.Globalization;
using Contracts.Common;
using Contracts.Protos.Post;
using Contracts.Results;
using Elasticsearch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Post.Application.Interfaces;
using Post.Application.ShortLinks;
using Post.Domain.Entities;
using Post.Domain.Interfaces;
using Post.Infrastructure.Sinks;

namespace Post.Application.Services;

public sealed class ShortLinkService(
    IPostUnitOfWork uow,
    IShortLinkSearchService searchService,
    IExportRelationResolver relations,
    IOptions<ShortLinkOptions> options,
    ILogger<ShortLinkService> logger) : IShortLinkService
{
    internal const int MaxPasswordLength = 100;
    private const int MinPasswordLength = 6;
    private const int MaxNoteLength = 500;
    private const int MaxLabelLength = 100;

    private const int MaxPartialSearchLength = 200;
    private static readonly TimeSpan NameLookupLimit = TimeSpan.FromSeconds(3);
    private static readonly string[] SearchableFields =
        ["codeSearch", "noteSearch", "targetUrlSearch", "targetLabelSearch", "targetSlugSearch", "utmCampaignSearch"];

    public async Task<ServiceResult<ShortLinkDetail>> GetAsync(
        ShortLinkLookup request,
        CancellationToken cancellationToken = default)
    {
        var query = uow.ShortLinks.Query().AsNoTracking();
        var code = ShortLinkCodes.Normalize(request.Code);
        var link = request.Id == 0 && ShortLinkCodes.IsValid(code)
            ? await query.SingleOrDefaultAsync(item => item.Code == code, cancellationToken)
            : await query.SingleOrDefaultAsync(item => item.Id == request.Id, cancellationToken);
        return link == null ? Failure(NotFound()) : await DetailAsync(link, cancellationToken);
    }

    public async Task<ServiceResult<ShortLinkCatalog>> ListAsync(
        ShortLinkParams request,
        CancellationToken cancellationToken = default)
    {
        var sort = request.Sort.Length == 0 ? "newest" : request.Sort;
        if (ValidateFilters(request, sort) is { } invalid) return ServiceResult<ShortLinkCatalog>.Failure(invalid);

        var backwards = request.Before.Length > 0;
        var position = backwards ? request.Before : request.After;
        ShortLinkCursor? cursor = null;
        if (position.Length > 0 && !ShortLinkCursor.TryDecode(position, sort, out cursor))
            return ServiceResult<ShortLinkCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));

        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);
        var found = HasFilters(request)
            ? await SearchAsync(request, sort, cursor, backwards, limit + 1, cancellationToken)
            : await ListFromDatabaseAsync(sort, cursor, backwards, limit + 1, cancellationToken);
        var page = CursorPagination.ProcessPage(found, limit, request.After.Length > 0, backwards,
            CursorHelper.Encode, reverse: backwards);
        var ids = page.Items.Select(item => item.LastId).ToArray();
        var byId = await uow.ShortLinks.Query().AsNoTracking().Where(link => ids.Contains(link.Id))
            .ToDictionaryAsync(link => link.Id, cancellationToken);
        var links = ids.Where(byId.ContainsKey).Select(id => byId[id]).ToList();

        var response = new ShortLinkCatalog
        {
            Before = page.BeforeCursor ?? string.Empty,
            After = page.AfterCursor ?? string.Empty
        };
        response.Links.AddRange(
            await DescribeAsync(links, await GetNamesAsync(links, cancellationToken), cancellationToken));
        return ServiceResult<ShortLinkCatalog>.Success(response);
    }

    public async Task<ServiceResult<ShortLinkStats>> GetStatsAsync(
        ShortLinkStatsQuery request,
        CancellationToken cancellationToken = default)
    {
        var link = await uow.ShortLinks.Query().AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.Id, cancellationToken);
        if (link == null) return ServiceResult<ShortLinkStats>.Failure(NotFound());

        var days = request.Days is 7 or 90 ? request.Days : 30;
        var start = ShortLinkVisitors.Day(DateTime.UtcNow).AddDays(1 - days);
        var clicks = await uow.ShortLinks.Clicks.AsNoTracking()
            .Where(item => item.LinkId == link.Id && item.Day >= start)
            .ToListAsync(cancellationToken);
        var byDay = clicks.ToLookup(item => item.Day, item => item.Clicks);

        var stats = new ShortLinkStats
        {
            Link = (await DescribeAsync([link], await GetNamesAsync([link], cancellationToken), cancellationToken))[0],
            Days = days,
            PeriodClicks = clicks.Sum(item => item.Clicks)
        };
        stats.Activity.AddRange(Enumerable.Range(0, days).Select(start.AddDays).Select(day => new ShortLinkDay
        {
            Date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Clicks = byDay[day].Sum()
        }));
        stats.Sources.AddRange(Shares(clicks.GroupBy(item => item.Source)));
        stats.Devices.AddRange(Shares(clicks.GroupBy(item => item.Device)));
        return ServiceResult<ShortLinkStats>.Success(stats);
    }

    public async Task<ServiceResult<ShortLinkDetail>> CreateAsync(
        ShortLinkCreation request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        var code = ShortLinkCodes.Normalize(request.Code);
        if (code.Length > 0 && !ShortLinkCodes.IsValid(code))
            return Failure(ServiceError.Validation(
                "Use 3 to 50 letters without accents, digits or hyphens.", "code", "short_link_code_invalid"));

        var now = DateTime.UtcNow;
        var link = new ShortLinkEntity
        {
            Code = code,
            IsActive = !request.HasIsActive || request.IsActive,
            CreatedBy = userId > 0 ? userId : null,
            CreatedAt = now,
            UpdatedAt = now
        };
        var error = await SetTargetAsync(link, request.TargetType, request.TargetId, request.TargetUrl, cancellationToken)
            ?? SetNote(link, request.Note)
            ?? SetLabel("utm_source", request.UtmSource, value => link.UtmSource = value)
            ?? SetLabel("utm_medium", request.UtmMedium, value => link.UtmMedium = value)
            ?? SetLabel("utm_campaign", request.UtmCampaign, value => link.UtmCampaign = value)
            ?? SetPassword(link, request.Password)
            ?? SetExpiry(link, request.ExpiresAt, now);
        if (error != null) return Failure(error);

        for (var attempt = 0; attempt < ShortLinkVisitService.MaxCodeAttempts; attempt++)
        {
            if (code.Length == 0) link.Code = ShortLinkCodes.Create();
            if (await uow.ShortLinks.TryAddAsync(link, cancellationToken)) return await DetailAsync(link, cancellationToken);
            if (code.Length > 0)
                return Failure(ServiceError.Conflict("This name is already in use.", "short_link_code_taken", "code"));
        }

        return Failure(ServiceError.Internal("Could not create a short link.", "short_link_code_exhausted"));
    }

    public async Task<ServiceResult<ShortLinkDetail>> UpdateAsync(
        ShortLinkUpdate request,
        CancellationToken cancellationToken = default)
    {
        var link = await uow.ShortLinks.Query().SingleOrDefaultAsync(item => item.Id == request.Id, cancellationToken);
        if (link == null) return Failure(NotFound());

        if (link.IsShared && (request.HasTargetType || request.HasUtmSource || request.HasUtmMedium ||
                request.HasUtmCampaign || request.HasPassword || request.HasExpiresAt))
            return Failure(ServiceError.FailedPrecondition(
                "Only the note and the state of a link from the share button can change.", "shared_link_locked"));

        var now = DateTime.UtcNow;
        ServiceError? error = null;
        if (request.HasTargetType)
            error = await SetTargetAsync(link, request.TargetType, request.TargetId, request.TargetUrl, cancellationToken);
        if (request.HasNote) error ??= SetNote(link, request.Note);
        if (request.HasUtmSource) error ??= SetLabel("utm_source", request.UtmSource, value => link.UtmSource = value);
        if (request.HasUtmMedium) error ??= SetLabel("utm_medium", request.UtmMedium, value => link.UtmMedium = value);
        if (request.HasUtmCampaign) error ??= SetLabel("utm_campaign", request.UtmCampaign, value => link.UtmCampaign = value);
        if (request.HasPassword) error ??= SetPassword(link, request.Password);
        if (request.HasExpiresAt) error ??= SetExpiry(link, request.ExpiresAt, now);
        if (error != null) return Failure(error);
        if (request.HasIsActive) link.IsActive = request.IsActive;

        link.UpdatedAt = now;
        // No UpdateAsync here. It would write every column and undo visits counted since the link was read.
        await uow.SaveChangesAsync(cancellationToken);
        return await DetailAsync(link, cancellationToken);
    }

    public async Task<ServiceResult<DeleteShortLinkResult>> DeleteAsync(
        ShortLinkLookup request,
        CancellationToken cancellationToken = default) =>
        await SoftDeleteAsync([request.Id], cancellationToken) > 0
            ? ServiceResult<DeleteShortLinkResult>.Success(new DeleteShortLinkResult { Success = true })
            : ServiceResult<DeleteShortLinkResult>.Failure(NotFound());

    public async Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default) =>
        ServiceResult<BatchDeletionResult>.Success(new BatchDeletionResult
        {
            DeletedCount = await SoftDeleteAsync([.. request.Ids], cancellationToken)
        });

    private Task<int> SoftDeleteAsync(long[] ids, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        return uow.ShortLinks.Where(link => ids.Contains(link.Id)).ExecuteUpdateAsync(link => link
            .SetProperty(item => item.DeletedAt, now)
            .SetProperty(item => item.UpdatedAt, now), cancellationToken);
    }

    private static bool HasFilters(ShortLinkParams request) =>
        request.Status.Length > 0 || request.TargetType.Length > 0 || request.Origin.Length > 0 ||
        request.HasHasPassword || Clean(request.Search).Length > 0;

    private async Task<List<ShortLinkCursor>> SearchAsync(
        ShortLinkParams request, string sort, ShortLinkCursor? cursor, bool backwards, int size,
        CancellationToken cancellationToken)
    {
        var field = sort == "clicks" ? "clickCount" : "createdAt";
        var order = backwards ? "asc" : "desc";
        var body = new Dictionary<string, object?>
        {
            ["size"] = size,
            ["_source"] = false,
            ["sort"] = new object[] { new Dictionary<string, object?> { [field] = order }, new { id = order } },
            ["query"] = BuildQuery(request, DateTime.UtcNow)
        };
        if (cursor != null)
            body["search_after"] = new object[] { sort == "clicks" ? cursor.Value : ToMilliseconds(cursor.Value), cursor.LastId };

        var result = await searchService.SearchAsync(body, cancellationToken: cancellationToken);
        // The position comes from the index. The link may have been opened or deleted since it was indexed.
        return [.. (result.Hits ?? []).Select(hit => new ShortLinkCursor
        {
            Sort = sort,
            Value = sort == "clicks" ? hit.Sort[0].GetInt64() : ToTicks(hit.Sort[0].GetInt64()),
            LastId = hit.Id
        })];
    }

    private async Task<List<ShortLinkCursor>> ListFromDatabaseAsync(
        string sort, ShortLinkCursor? cursor, bool backwards, int size, CancellationToken cancellationToken)
    {
        var query = uow.ShortLinks.Query();
        if (cursor != null) query = Seek(query, sort, cursor, backwards);
        query = (sort, backwards) switch
        {
            ("clicks", false) => query.OrderByDescending(link => link.ClickCount).ThenByDescending(link => link.Id),
            ("clicks", true) => query.OrderBy(link => link.ClickCount).ThenBy(link => link.Id),
            (_, false) => query.OrderByDescending(link => link.CreatedAt).ThenByDescending(link => link.Id),
            _ => query.OrderBy(link => link.CreatedAt).ThenBy(link => link.Id)
        };
        var rows = await query.Take(size)
            .Select(link => new { link.Id, link.ClickCount, link.CreatedAt }).ToListAsync(cancellationToken);
        return rows.ConvertAll(row => new ShortLinkCursor
        {
            Sort = sort,
            Value = sort == "clicks" ? row.ClickCount : row.CreatedAt.Ticks,
            LastId = row.Id
        });
    }

    private static Dictionary<string, object?> BuildQuery(ShortLinkParams request, DateTime now)
    {
        var filter = new List<object>();
        var mustNot = new List<object>();
        var expired = ElasticsearchQuery.Range("expiresAt", lte: now);
        if (request.Status.Length > 0) filter.Add(ElasticsearchQuery.Term("isActive", request.Status != "disabled"));
        if (request.Status == "active") mustNot.Add(expired);
        if (request.Status == "expired") filter.Add(expired);
        if (request.TargetType.Length > 0) filter.Add(ElasticsearchQuery.Term("targetType", request.TargetType));
        if (request.Origin.Length > 0) filter.Add(ElasticsearchQuery.Term("isShared", request.Origin == "share"));
        if (request.HasHasPassword) filter.Add(ElasticsearchQuery.Term("hasPassword", request.HasPassword));

        var search = Clean(request.Search);
        if (search.Length > ShortLinkTargets.MaxLength) return ElasticsearchQuery.MatchNone();
        if (search.Length > 0) filter.Add(ElasticsearchQuery.Should(SearchAlternatives(search)));
        return ElasticsearchQuery.Bool(filter: filter, mustNot: mustNot);
    }

    private static object[] SearchAlternatives(string search)
    {
        // Long wildcard patterns can exceed Lucene's complexity limit. Match the entire pasted value instead.
        if (search.Length > MaxPartialSearchLength)
            return [.. SearchableFields.Select(field => ElasticsearchQuery.Term(field, search))];

        var pattern = $"*{search.Replace(@"\", @"\\").Replace("*", @"\*").Replace("?", @"\?")}*";
        var alternatives = new List<object>
        {
            ElasticsearchQuery.MultiMatch(search, ["note", "targetLabel", "utmCampaign"], @operator: "and")
        };
        alternatives.AddRange(SearchableFields.Select(field =>
            ElasticsearchQuery.Wildcard(field, pattern, caseInsensitive: true)));

        const string author = "/authors/";
        if (search.StartsWith(author, StringComparison.OrdinalIgnoreCase) && long.TryParse(search[author.Length..], out var id))
            alternatives.Add(ElasticsearchQuery.Filter(
                ElasticsearchQuery.Term("targetType", "author"), ElasticsearchQuery.Term("targetId", id)));
        return [.. alternatives];
    }

    private static long ToMilliseconds(long ticks) =>
        (ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond;

    private static long ToTicks(long milliseconds) =>
        DateTime.UnixEpoch.Ticks + milliseconds * TimeSpan.TicksPerMillisecond;

    private static IQueryable<ShortLinkEntity> Seek(
        IQueryable<ShortLinkEntity> query, string sort, ShortLinkCursor cursor, bool backwards)
    {
        var (value, id) = (cursor.Value, cursor.LastId);
        if (sort == "clicks")
            return backwards
                ? query.Where(link => link.ClickCount > value || link.ClickCount == value && link.Id > id)
                : query.Where(link => link.ClickCount < value || link.ClickCount == value && link.Id < id);

        var createdAt = new DateTime(value, DateTimeKind.Utc);
        return backwards
            ? query.Where(link => link.CreatedAt > createdAt || link.CreatedAt == createdAt && link.Id > id)
            : query.Where(link => link.CreatedAt < createdAt || link.CreatedAt == createdAt && link.Id < id);
    }

    private static ServiceError? ValidateFilters(ShortLinkParams request, string sort)
    {
        if (request.After.Length > 0 && request.Before.Length > 0)
            return ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor");
        if (request.Status is not ("" or "active" or "disabled" or "expired"))
            return ServiceError.Validation("Unknown link state.", "status");
        if (request.TargetType is not ("" or "post" or "author" or "url"))
            return ServiceError.Validation("Unknown target type.", "target_type");
        if (request.Origin is not ("" or "admin" or "share"))
            return ServiceError.Validation("Unknown origin.", "origin");
        return sort is "newest" or "clicks" ? null : ServiceError.Validation("Unknown order.", "sort");
    }

    private async Task<ServiceError?> SetTargetAsync(
        ShortLinkEntity link, string type, long id, string rawUrl, CancellationToken cancellationToken)
    {
        string? url = null;
        switch (type)
        {
            case "url":
                if (!ShortLinkTargets.TryNormalize(rawUrl, options.Value.PublicUrl, out url))
                    return ServiceError.Validation(
                        "Enter a public web address that is not itself a short link.", "target_url", "short_link_url_invalid");
                break;
            case "post":
                if (!await uow.Posts.Query().Where(ShortLinkVisitService.IsPublic(DateTime.UtcNow))
                        .AnyAsync(post => post.Id == id, cancellationToken))
                    return ServiceError.Validation("Choose a published post.", "target_id", "short_link_post_invalid");
                break;
            case "author":
                if (id <= 0 || string.IsNullOrWhiteSpace(
                        (await relations.GetUserNamesAsync([id], cancellationToken)).GetValueOrDefault(id)))
                    return ServiceError.Validation("Choose an existing author.", "target_id", "short_link_author_invalid");
                break;
            default:
                return ServiceError.Validation("Choose a post, an author or a web address.", "target_type");
        }

        link.TargetType = type;
        link.TargetId = url == null ? id : null;
        link.TargetUrl = url;
        return null;
    }

    private static ServiceError? SetNote(ShortLinkEntity link, string raw)
    {
        var note = Clean(raw);
        if (note.Length > MaxNoteLength)
            return ServiceError.Validation($"A note has at most {MaxNoteLength} characters.", "note", "short_link_note_too_long");
        link.Note = note.Length == 0 ? null : note;
        return null;
    }

    private static ServiceError? SetLabel(string field, string raw, Action<string?> set)
    {
        var label = Clean(raw);
        if (label.Length > MaxLabelLength)
            return ServiceError.Validation(
                $"A label has at most {MaxLabelLength} characters.", field, "short_link_label_too_long");
        set(label.Length == 0 ? null : label);
        return null;
    }

    private static ServiceError? SetPassword(ShortLinkEntity link, string rawPassword)
    {
        var password = NormalizePassword(rawPassword);
        if (password.Length is > 0 and < MinPasswordLength or > MaxPasswordLength)
            return ServiceError.Validation(
                $"A password has {MinPasswordLength} to {MaxPasswordLength} characters.", "password", "short_link_password_invalid");
        link.PasswordHash = password.Length == 0 ? null : PasswordHasher.Hash(password);
        link.FailedUnlocks = 0;
        link.FailedUnlocksSince = null;
        return null;
    }

    /// <summary>Some keyboards write a letter and its accent as one character, others as two.</summary>
    internal static string NormalizePassword(string password) => password.Normalize();

    private static ServiceError? SetExpiry(ShortLinkEntity link, string raw, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            link.ExpiresAt = null;
            return null;
        }
        if (!DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var expiresAt) ||
            expiresAt.UtcDateTime <= now)
            return ServiceError.Validation("Choose a time in the future.", "expires_at", "short_link_expiry_invalid");
        link.ExpiresAt = expiresAt.UtcDateTime;
        return null;
    }

    private async Task<ServiceResult<ShortLinkDetail>> DetailAsync(ShortLinkEntity link, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<long, string> names = new Dictionary<long, string>();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(NameLookupLimit);
        try
        {
            names = await GetNamesAsync([link], limit.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The link may have been saved a moment ago. An error now would make somebody create it again.
            logger.LogWarning(exception, "Could not look up the names of short link {ShortLinkId}", link.Id);
        }

        return ServiceResult<ShortLinkDetail>.Success(new ShortLinkDetail
        {
            Link = (await DescribeAsync([link], names, cancellationToken))[0]
        });
    }

    private Task<IReadOnlyDictionary<long, string>> GetNamesAsync(
        IEnumerable<ShortLinkEntity> links, CancellationToken cancellationToken) =>
        relations.GetUserNamesAsync(
            links.SelectMany(link => new[] { link.CreatedBy ?? 0, link.TargetType == "author" ? link.TargetId ?? 0 : 0 }),
            cancellationToken);

    private async Task<List<ShortLinkRecord>> DescribeAsync(
        IReadOnlyCollection<ShortLinkEntity> links,
        IReadOnlyDictionary<long, string> names,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var postIds = links.Where(link => link.TargetType == "post").Select(link => link.TargetId).ToArray();
        var posts = await uow.Posts.Query().AsNoTracking().IgnoreQueryFilters()
            .Where(post => postIds.Contains(post.Id))
            .Select(post => new PostEntity
            {
                Id = post.Id, Title = post.Title, Slug = post.Slug, Status = post.Status,
                PublishedAt = post.PublishedAt, DeletedAt = post.DeletedAt
            })
            .ToDictionaryAsync(post => post.Id, cancellationToken);
        var isPublic = ShortLinkVisitService.IsPublic(now).Compile();

        return links.Select(link =>
        {
            var id = link.TargetId ?? 0;
            var post = link.TargetType == "post" ? posts.GetValueOrDefault(id) : null;
            var (label, url, available) = link.TargetType switch
            {
                "post" => (post?.Title, post is { DeletedAt: null } ? $"/posts/{post.Slug}" : null,
                    post != null && isPublic(post)),
                "author" => (names.GetValueOrDefault(id), $"/authors/{id}", true),
                _ => (link.TargetUrl, link.TargetUrl, true)
            };
            return new ShortLinkRecord
            {
                Id = link.Id,
                Code = link.Code,
                ShortUrl = $"{options.Value.PublicUrl.TrimEnd('/')}/s/{link.Code}",
                TargetType = link.TargetType,
                TargetId = id,
                TargetLabel = label ?? string.Empty,
                TargetUrl = url ?? string.Empty,
                TargetAvailable = available,
                IsShared = link.IsShared,
                Note = link.Note ?? string.Empty,
                UtmSource = link.UtmSource ?? string.Empty,
                UtmMedium = link.UtmMedium ?? string.Empty,
                UtmCampaign = link.UtmCampaign ?? string.Empty,
                HasPassword = link.PasswordHash != null,
                ExpiresAt = link.ExpiresAt?.ToString("O") ?? string.Empty,
                IsActive = link.IsActive,
                Status = !link.IsActive ? "disabled" : link.ExpiresAt <= now ? "expired" : "active",
                ClickCount = link.ClickCount,
                LastClickedAt = link.LastClickedAt?.ToString("O") ?? string.Empty,
                CreatedByName = names.GetValueOrDefault(link.CreatedBy ?? 0) ?? string.Empty,
                CreatedAt = link.CreatedAt.ToString("O"),
                UpdatedAt = link.UpdatedAt.ToString("O")
            };
        }).ToList();
    }

    private static IEnumerable<ShortLinkShare> Shares(IEnumerable<IGrouping<string, ShortLinkClickEntity>> groups) =>
        groups.Select(group => new ShortLinkShare { Name = group.Key, Clicks = group.Sum(item => item.Clicks) })
            .OrderByDescending(share => share.Clicks).ThenBy(share => share.Name, StringComparer.Ordinal);

    // PostgreSQL text cannot hold a null character.
    private static string Clean(string text) => text.Replace("\0", string.Empty).Trim();

    private static ServiceResult<ShortLinkDetail> Failure(ServiceError error) => ServiceResult<ShortLinkDetail>.Failure(error);

    private static ServiceError NotFound() => ServiceError.NotFound("Short link not found.", "short_link_not_found");
}
