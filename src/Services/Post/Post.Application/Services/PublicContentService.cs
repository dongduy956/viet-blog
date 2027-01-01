using Contracts.Protos.Post;
using Contracts.Results;
using Post.Application.Interfaces;
using Post.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Post.Application.Services;

public class PublicContentService(IPostUnitOfWork uow) : IPublicContentService
{
    private const int CategoryRow = 1;
    private const int TagRow = 2;
    private const int AuthorCategoryRow = 3;
    private const int FacetRow = 4;
    private const int TagCountRow = 5;
    private const int Facet24Hours = 1;
    private const int Facet7Days = 2;
    private const int Facet30Days = 4;
    private const int FacetYear = 8;
    private const int FacetUnder5Minutes = 16;
    private const int Facet5To10Minutes = 32;
    private const int FacetOver10Minutes = 64;

    public async Task<ServiceResult<ContentOverviewSummary>> GetOverviewAsync(
        ContentOverviewQuery request,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var startOfYear = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var postsQuery = uow.Posts.Query().AsNoTracking()
            .Where(post => post.Status == "published" && post.PublishedAt != null && post.PublishedAt <= now);
        if (request.AuthorId > 0)
            postsQuery = postsQuery.Where(post => post.AuthorId == request.AuthorId);
        if (!string.IsNullOrWhiteSpace(request.CategorySlug))
        {
            var slug = request.CategorySlug.Trim();
            postsQuery = postsQuery.Where(post => post.Category != null &&
                (post.Category.Slug == slug || post.Category.Parent != null && post.Category.Parent.Slug == slug));
        }

        var categoryRows = uow.Categories.Query().AsNoTracking().Select(category => new
        {
            RowKind = CategoryRow,
            Id = (long?)category.Id,
            Name = (string?)(category.Name + ""),
            Slug = (string?)(category.Slug + ""),
            Description = (string?)((category.Description ?? "") + ""),
            category.ParentId,
            SortOrder = (int?)category.SortOrder,
            IsActive = (bool?)category.IsActive,
            AuthorId = (long?)null,
            CategoryId = (long?)null,
            PostCount = (long?)null,
            ViewCount = (long?)null
        });
        var tagRows = uow.Tags.Query().AsNoTracking().Where(tag => tag.IsActive).Select(tag => new
        {
            RowKind = TagRow,
            Id = (long?)tag.Id,
            Name = (string?)(tag.Name + ""),
            Slug = (string?)(tag.Slug + ""),
            Description = (string?)"",
            ParentId = (long?)null,
            SortOrder = (int?)null,
            IsActive = (bool?)true,
            AuthorId = (long?)null,
            CategoryId = (long?)null,
            PostCount = (long?)null,
            ViewCount = (long?)null
        });
        var authorCategoryRows = postsQuery.GroupBy(post => new { post.AuthorId, post.CategoryId })
            .Select(group => new
            {
                RowKind = AuthorCategoryRow,
                Id = (long?)null,
                Name = (string?)null,
                Slug = (string?)null,
                Description = (string?)null,
                ParentId = (long?)null,
                SortOrder = (int?)null,
                IsActive = (bool?)null,
                AuthorId = (long?)group.Key.AuthorId,
                group.Key.CategoryId,
                PostCount = (long?)group.LongCount(),
                ViewCount = (long?)group.Sum(post => post.ViewCount)
            });
        var facetRows = postsQuery.GroupBy(post =>
                (post.PublishedAt >= now.AddDays(-1) ? Facet24Hours : 0) +
                (post.PublishedAt >= now.AddDays(-7) ? Facet7Days : 0) +
                (post.PublishedAt >= now.AddDays(-30) ? Facet30Days : 0) +
                (post.PublishedAt >= startOfYear ? FacetYear : 0) +
                (post.ReadingTimeMinutes < 5 ? FacetUnder5Minutes : 0) +
                (post.ReadingTimeMinutes >= 5 && post.ReadingTimeMinutes <= 10 ? Facet5To10Minutes : 0) +
                (post.ReadingTimeMinutes > 10 ? FacetOver10Minutes : 0))
            .Select(group => new
            {
                RowKind = FacetRow,
                Id = (long?)group.Key,
                Name = (string?)null,
                Slug = (string?)null,
                Description = (string?)null,
                ParentId = (long?)null,
                SortOrder = (int?)null,
                IsActive = (bool?)null,
                AuthorId = (long?)null,
                CategoryId = (long?)null,
                PostCount = (long?)group.LongCount(),
                ViewCount = (long?)null
            });
        var tagCountRows = postsQuery.SelectMany(post => post.Tags.Where(tag => tag.IsActive))
            .GroupBy(tag => tag.Id).Select(group => new
            {
                RowKind = TagCountRow,
                Id = (long?)group.Key,
                Name = (string?)null,
                Slug = (string?)null,
                Description = (string?)null,
                ParentId = (long?)null,
                SortOrder = (int?)null,
                IsActive = (bool?)null,
                AuthorId = (long?)null,
                CategoryId = (long?)null,
                PostCount = (long?)group.LongCount(),
                ViewCount = (long?)null
            });
        var rows = await categoryRows.Concat(tagRows).Concat(authorCategoryRows).Concat(facetRows)
            .Concat(tagCountRows).ToListAsync(cancellationToken);

        var categoriesById = rows.Where(row => row.RowKind == CategoryRow && row.Id.HasValue)
            .ToDictionary(row => row.Id!.Value);
        var categoryCounts = new Dictionary<long, long>();
        var categoryAuthors = new Dictionary<long, HashSet<long>>();
        var authorCategoryStatistics = rows.Where(row => row.RowKind == AuthorCategoryRow).ToList();
        foreach (var statistic in authorCategoryStatistics)
        {
            if (statistic.CategoryId == null ||
                !categoriesById.TryGetValue(statistic.CategoryId.Value, out var category))
                continue;
            var categoryIds = new long?[] { category.Id, category.ParentId }.Where(id => id.HasValue)
                .Select(id => id!.Value).Distinct();
            foreach (var categoryId in categoryIds)
            {
                categoryCounts[categoryId] = categoryCounts.GetValueOrDefault(categoryId) + statistic.PostCount!.Value;
                if (!categoryAuthors.TryGetValue(categoryId, out var authors))
                    categoryAuthors[categoryId] = authors = [];
                authors.Add(statistic.AuthorId!.Value);
            }
        }
        var categories = categoriesById.Values.Where(category => category.IsActive == true)
            .OrderBy(category => category.SortOrder).ThenBy(category => category.Id)
            .Select(category => new PublicCategoryStatistic
            {
                Id = category.Id!.Value,
                Name = category.Name!,
                Slug = category.Slug!,
                Description = category.Description ?? string.Empty,
                ParentId = category.ParentId ?? 0,
                SortOrder = category.SortOrder ?? 0,
                PostCount = categoryCounts.GetValueOrDefault(category.Id.Value),
                AuthorCount = categoryAuthors.GetValueOrDefault(category.Id.Value)?.Count ?? 0
            })
            .ToList();
        var tagCounts = rows.Where(row => row.RowKind == TagCountRow && row.Id.HasValue)
            .ToDictionary(row => row.Id!.Value, row => row.PostCount ?? 0);
        var tags = rows.Where(row => row.RowKind == TagRow && row.Id.HasValue)
            .Select(tag => new PublicTagStatistic
            {
                Id = tag.Id!.Value,
                Name = tag.Name!,
                Slug = tag.Slug!,
                PostCount = tagCounts.GetValueOrDefault(tag.Id.Value)
            })
            .OrderByDescending(tag => tag.PostCount).ThenBy(tag => tag.Id).ToList();
        var orderedAuthors = authorCategoryStatistics.GroupBy(row => row.AuthorId!.Value)
            .Select(group => new PublicAuthorStatistic
            {
                AuthorId = group.Key,
                PostCount = group.Sum(row => row.PostCount ?? 0),
                ViewCount = group.Sum(row => row.ViewCount ?? 0),
                TopicCount = group.LongCount()
            })
            .OrderByDescending(author => author.PostCount).ThenBy(author => author.AuthorId).ToList();
        var facetStatistics = rows.Where(row => row.RowKind == FacetRow).ToList();
        long FacetCount(int facet) => facetStatistics
            .Where(row => ((row.Id ?? 0) & facet) != 0).Sum(row => row.PostCount ?? 0);
        var facets = new List<PublicContentFacet>
        {
            new() { Key = "24h", PostCount = FacetCount(Facet24Hours) },
            new() { Key = "7d", PostCount = FacetCount(Facet7Days) },
            new() { Key = "30d", PostCount = FacetCount(Facet30Days) },
            new() { Key = "1y", PostCount = FacetCount(FacetYear) },
            new() { Key = "<5", PostCount = FacetCount(FacetUnder5Minutes) },
            new() { Key = "5-10", PostCount = FacetCount(Facet5To10Minutes) },
            new() { Key = ">10", PostCount = FacetCount(FacetOver10Minutes) }
        };
        var response = new ContentOverviewSummary
        {
            TotalPosts = authorCategoryStatistics.Sum(row => row.PostCount ?? 0),
            TotalAuthors = orderedAuthors.Count,
            TotalViews = authorCategoryStatistics.Sum(row => row.ViewCount ?? 0)
        };
        response.Categories.AddRange(categories);
        response.Tags.AddRange(tags);
        response.Authors.AddRange(orderedAuthors);
        response.Facets.AddRange(facets);
        return ServiceResult<ContentOverviewSummary>.Success(response);
    }

    public async Task<ServiceResult<MostViewedPosts>> GetMostViewedAsync(
        MostViewedPostsQuery request,
        CancellationToken cancellationToken = default)
    {
        var metric = request.Metric.Length == 0 ? "views" : request.Metric;
        if (metric is not ("views" or "comments" or "saves"))
            return ServiceResult<MostViewedPosts>.Failure(
                ServiceError.Validation("Metric must be views, comments or saves.", "metric", "invalid_metric"));
        TimeSpan? period = request.Period switch
        {
            "24h" => TimeSpan.FromHours(24),
            "7d" => TimeSpan.FromDays(7),
            "30d" => TimeSpan.FromDays(30),
            _ => null
        };
        // All-time views are already stored on the post and served by ListPublicPosts.
        if (period == null && (request.Period != "all" || metric == "views"))
            return ServiceResult<MostViewedPosts>.Failure(
                ServiceError.Validation("Period must be 24h, 7d or 30d.", "period", "invalid_period"));

        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 5, 1, 100);
        var now = DateTime.UtcNow;
        var since = period == null ? DateTime.UnixEpoch : now - period.Value;
        var postIds = metric switch
        {
            "comments" => uow.Comments.Query().AsNoTracking()
                .Where(comment => comment.Status == "approved" && comment.CreatedAt >= since && comment.CreatedAt <= now)
                .Select(comment => comment.PostId),
            "saves" => uow.SavedPosts.Query().AsNoTracking()
                .Where(saved => saved.SavedAt >= since && saved.SavedAt <= now)
                .Select(saved => saved.PostId),
            _ => uow.PostViews.Query().AsNoTracking()
                .Where(view => view.ViewedAt >= since && view.ViewedAt <= now)
                .Select(view => view.PostId)
        };
        var counts = postIds.GroupBy(postId => postId)
            .Select(group => new { PostId = group.Key, Count = group.LongCount() });
        var posts = await (
            from post in uow.Posts.Query().AsNoTracking()
            join ranked in counts on post.Id equals ranked.PostId
            where post.Status == "published" && post.PublishedAt != null && post.PublishedAt <= now
            orderby ranked.Count descending, post.Id
            select new
            {
                post.Id,
                post.Title,
                post.Slug,
                CategoryName = post.Category == null ? "" : post.Category.Name,
                post.PublishedAt,
                ranked.Count
            }).Take(limit).ToListAsync(cancellationToken);

        var response = new MostViewedPosts();
        response.Posts.AddRange(posts.Select(post => new RankedPost
        {
            Id = post.Id,
            Title = post.Title,
            Slug = post.Slug,
            CategoryName = post.CategoryName,
            PublishedAt = post.PublishedAt!.Value.ToString("O"),
            ViewCount = post.Count
        }));
        return ServiceResult<MostViewedPosts>.Success(response);
    }

    public async Task<ServiceResult<ReadingReport>> GetReadingReportAsync(
        ReadingReportQuery request,
        CancellationToken cancellationToken = default)
    {
        var from = request.From?.ToDateTime() ?? DateTime.UnixEpoch;
        var to = request.To?.ToDateTime() ?? DateTime.UtcNow;
        if (from >= to)
            return ServiceResult<ReadingReport>.Failure(
                ServiceError.Validation("The start must be before the end.", "from", "invalid_range"));

        var views = uow.PostViews.Query().AsNoTracking()
            .Where(view => view.ViewedAt >= from && view.ViewedAt < to);
        var saves = uow.SavedPosts.Query().AsNoTracking()
            .Where(saved => saved.SavedAt >= from && saved.SavedAt < to);
        var comments = uow.Comments.Query().AsNoTracking()
            .Where(comment => comment.Status == "approved" && comment.CreatedAt >= from && comment.CreatedAt < to);
        if (request.PostId > 0)
        {
            views = views.Where(view => view.PostId == request.PostId);
            saves = saves.Where(saved => saved.PostId == request.PostId);
            comments = comments.Where(comment => comment.PostId == request.PostId);
        }

        var signedIn = views.Where(view => view.ViewerId != null);
        var total = await views.LongCountAsync(cancellationToken);
        var signedInViews = await signedIn.LongCountAsync(cancellationToken);
        return ServiceResult<ReadingReport>.Success(new ReadingReport
        {
            Views = total,
            SignedInViews = signedInViews,
            GuestViews = total - signedInViews,
            SignedInReaders = await signedIn.Select(view => view.ViewerId).Distinct().LongCountAsync(cancellationToken),
            CompletedViews = await signedIn.LongCountAsync(view => view.ReadingProgress >= 100, cancellationToken),
            AverageProgress = Math.Round(
                await signedIn.AverageAsync(view => (double?)view.ReadingProgress, cancellationToken) ?? 0, 1),
            Saves = await saves.LongCountAsync(cancellationToken),
            Comments = await comments.LongCountAsync(cancellationToken)
        });
    }

    public async Task<ServiceResult<ReaderDashboardSummary>> GetDashboardAsync(
        ReaderDashboardQuery request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<ReaderDashboardSummary>.Failure(ServiceError.Unauthorized());
        var days = Math.Clamp(request.Days > 0 ? request.Days : 30, 1, 90);
        var now = DateTime.UtcNow;
        var start = now.Date.AddDays(1 - days);
        var previousStart = start.AddDays(-days);
        var views = await uow.PostViews.Query().AsNoTracking()
            .Where(view => view.ViewerId == userId && view.ViewedAt >= previousStart && view.ViewedAt <= now &&
                view.Post.Status == "published" && view.Post.PublishedAt != null && view.Post.PublishedAt <= now)
            .Select(view => new
            {
                view.PostId,
                view.ViewedAt,
                view.ReadingProgress,
                view.Post.Title,
                view.Post.Slug,
                view.Post.CoverMediaId,
                view.Post.ReadingTimeMinutes,
                view.Post.CategoryId,
                CategoryName = view.Post.Category == null ? "" : view.Post.Category.Name
            }).ToListAsync(cancellationToken);
        var current = views.Where(view => view.ViewedAt >= start).ToList();
        var previous = views.Where(view => view.ViewedAt < start).ToList();
        var readings = current.GroupBy(view => view.PostId)
            .Select(group => group.OrderByDescending(view => view.ReadingProgress)
                .ThenByDescending(view => view.ViewedAt).First()).ToList();
        var previousReadings = previous.GroupBy(view => view.PostId)
            .Select(group => group.OrderByDescending(view => view.ReadingProgress).First()).ToList();
        var savedQuery = uow.SavedPosts.Query().AsNoTracking().Where(saved => saved.UserId == userId && saved.SavedAt <= now &&
            saved.Post.Status == "published" && saved.Post.PublishedAt != null && saved.Post.PublishedAt <= now);
        var savedCount = await savedQuery.LongCountAsync(cancellationToken);
        var periodSaves = savedQuery.Where(saved => saved.SavedAt >= start);
        var savesByDate = await periodSaves.GroupBy(saved => saved.SavedAt.Date)
            .Select(group => new { Date = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(day => day.Date, day => day.Count, cancellationToken);
        var commentsByDate = await uow.Comments.Query().AsNoTracking()
            .Where(comment => comment.UserId == userId && comment.CreatedAt >= start && comment.CreatedAt <= now &&
                comment.Post.Status == "published" && comment.Post.PublishedAt <= now &&
                (comment.Status == "pending" || comment.Status == "approved"))
            .GroupBy(comment => comment.CreatedAt.Date)
            .Select(group => new
            {
                Date = group.Key,
                Approved = group.LongCount(comment => comment.Status == "approved"),
                Pending = group.LongCount(comment => comment.Status == "pending")
            }).ToDictionaryAsync(day => day.Date, cancellationToken);
        var savedActivities = await periodSaves.OrderByDescending(saved => saved.SavedAt).Take(10)
            .Select(saved => new { saved.PostId, saved.Post.Slug, saved.Post.Title, saved.Post.CoverMediaId, saved.SavedAt })
            .ToListAsync(cancellationToken);
        var activities = current.OrderByDescending(view => view.ViewedAt).DistinctBy(view => view.PostId).Take(10)
            .Select(view => new ReaderActivity
            {
                Type = "read",
                PostId = view.PostId,
                Slug = view.Slug,
                Title = view.Title,
                CoverMediaId = view.CoverMediaId ?? 0,
                OccurredAt = view.ViewedAt.ToString("O")
            })
            .Concat(savedActivities.Select(saved => new ReaderActivity
            {
                Type = "save",
                PostId = saved.PostId,
                Slug = saved.Slug,
                Title = saved.Title,
                CoverMediaId = saved.CoverMediaId ?? 0,
                OccurredAt = saved.SavedAt.ToString("O")
            }))
            .OrderByDescending(activity => activity.OccurredAt).Take(10).ToList();
        var viewsByDate = current.ToLookup(view => view.ViewedAt.Date);
        var daily = Enumerable.Range(0, days).Select(offset =>
        {
            var date = start.AddDays(offset);
            var dayReadings = viewsByDate[date].GroupBy(view => view.PostId)
                .Select(group => group.OrderByDescending(view => view.ReadingProgress).First()).ToList();
            commentsByDate.TryGetValue(date, out var comments);
            return new ReadingDay
            {
                Date = date.ToString("yyyy-MM-dd"),
                PostCount = dayReadings.Count,
                CompletedCount = dayReadings.LongCount(view => view.ReadingProgress >= 100),
                SavedCount = savesByDate.GetValueOrDefault(date),
                CommentCount = comments == null ? 0 : comments.Approved + comments.Pending,
                ReadingMinutes = dayReadings.Sum(view =>
                    (long)Math.Round(view.ReadingTimeMinutes * view.ReadingProgress / 100d))
            };
        }).ToList();
        var categories = readings.Where(view => view.CategoryId != null)
            .GroupBy(view => new { view.CategoryId, view.CategoryName })
            .Select(group => new ReaderCategory
            {
                Id = group.Key.CategoryId!.Value,
                Name = group.Key.CategoryName,
                PostCount = group.LongCount()
            })
            .OrderByDescending(category => category.PostCount).ToList();
        var response = new ReaderDashboardSummary
        {
            ReadCount = readings.Count,
            ReadingMinutes = readings.Sum(view =>
                (long)Math.Round(view.ReadingTimeMinutes * view.ReadingProgress / 100d)),
            PreviousReadCount = previousReadings.Count,
            PreviousReadingMinutes = previousReadings.Sum(view =>
                (long)Math.Round(view.ReadingTimeMinutes * view.ReadingProgress / 100d)),
            SavedCount = savedCount,
            NewSavedCount = savesByDate.Values.Sum(),
            PendingComments = commentsByDate.Values.Sum(day => day.Pending),
            ApprovedComments = commentsByDate.Values.Sum(day => day.Approved),
            CompletedCount = readings.LongCount(view => view.ReadingProgress >= 100)
        };
        response.UnfinishedPosts.AddRange(readings.Where(view => view.ReadingProgress < 100)
            .OrderByDescending(view => view.ViewedAt).ThenBy(view => view.PostId).Take(3)
            .Select(view => new ReaderActivity
            {
                Type = "read",
                PostId = view.PostId,
                Slug = view.Slug,
                Title = view.Title,
                ReadingProgress = view.ReadingProgress,
                OccurredAt = view.ViewedAt.ToString("O")
            }));
        response.Days.AddRange(daily);
        response.Categories.AddRange(categories);
        response.Activities.AddRange(activities);
        return ServiceResult<ReaderDashboardSummary>.Success(response);
    }

    public async Task<ServiceResult<PostActionResult>> RecordProgressAsync(
        ReadingProgressUpdate request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<PostActionResult>.Failure(ServiceError.Unauthorized());
        if (request.Progress is < 0 or > 100)
            return ServiceResult<PostActionResult>.Failure(
                ServiceError.Validation("Progress must be between 0 and 100", "progress", "invalid_progress"));
        var now = DateTime.UtcNow;
        var view = await uow.PostViews.Query().Where(item => item.ViewerId == userId && item.PostId == request.PostId &&
                item.Post.Status == "published" && item.Post.PublishedAt != null && item.Post.PublishedAt <= now)
            .OrderByDescending(item => item.ViewedAt).ThenByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (view == null)
            return ServiceResult<PostActionResult>.Failure(
                ServiceError.NotFound("Reading history not found", "reading_history_not_found"));
        view.ReadingProgress = Math.Max(view.ReadingProgress, request.Progress);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<PostActionResult>.Success(
            new PostActionResult { Success = true });
    }
}
