using System.Text.Json;
using Contracts.Common;
using Contracts.Protos.Post;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Reporting.Domain.Entities;
using Reporting.Domain.Interfaces;

namespace Reporting.Application.Services;

public sealed class AdminContentDashboardService(
    IReportingUnitOfWork unitOfWork,
    ICurrentUser currentUser) : IAdminContentDashboardService
{
    private IQueryable<ReportPostEntity> Posts => unitOfWork.Posts.Query().AsNoTracking();
    private IQueryable<ReportCommentEntity> Comments => unitOfWork.Comments.Query().AsNoTracking();
    private IQueryable<ReportPostViewEntity> PostViews => unitOfWork.PostViews.Query().AsNoTracking();
    private IQueryable<ReportCategoryEntity> Categories => unitOfWork.Categories.Query().AsNoTracking();
    private IQueryable<ReportTagEntity> Tags => unitOfWork.Tags.Query().AsNoTracking();
    private IQueryable<ReportSeriesEntity> Series => unitOfWork.Series.Query().AsNoTracking();

    public async Task<ServiceResult<AdminContentDashboard>> GetAsync(
        AdminContentDashboardQuery request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var canReadPosts = currentUser.HasPermission("posts:1");
        var canReadComments = currentUser.HasPermission("comments:1");
        var canReadCategories = currentUser.HasPermission("categories:1");
        var canReadTags = currentUser.HasPermission("tags:1");
        var canReadSeries = currentUser.HasPermission("series:1");
        var period = new ReportPeriod(request.Days);
        var topLimit = Math.Clamp(request.TopLimit > 0 ? request.TopLimit : 5, 3, 10);
        var response = new AdminContentDashboard
        {
            GeneratedAt = period.Now.ToString("O"),
            Days = period.Days,
            CanReadPosts = canReadPosts,
            CanReadComments = canReadComments,
            CanReadCategories = canReadCategories,
            CanReadTags = canReadTags,
            CanReadSeries = canReadSeries,
            PreviousTotals = new DashboardActivityDay
            {
                Date = period.PreviousStart.AddHours(ReportPeriod.OffsetHours).ToString("yyyy-MM-dd")
            }
        };

        Dictionary<DateTime, long> postActivity = [];
        Dictionary<DateTime, long> viewActivity = [];
        Dictionary<DateTime, long> commentActivity = [];

        if (canReadPosts)
        {
            await PopulatePostMetricsAsync(response, period, topLimit, cancellationToken);
            await PopulateViewRankingsAsync(response, period, topLimit, cancellationToken);
            postActivity = await Posts
                .Where(post => post.PublishedAt >= period.PreviousStart && post.PublishedAt <= period.Now)
                .GroupBy(post => post.PublishedAt!.Value.AddHours(ReportPeriod.OffsetHours).Date)
                .Select(group => new { Date = group.Key, Count = group.LongCount() })
                .ToDictionaryAsync(item => item.Date, item => item.Count, cancellationToken);
            viewActivity = await PostViews
                .Where(view => view.ViewedAt >= period.PreviousStart && view.ViewedAt <= period.Now)
                .GroupBy(view => view.ViewedAt.AddHours(ReportPeriod.OffsetHours).Date)
                .Select(group => new { Date = group.Key, Count = group.LongCount() })
                .ToDictionaryAsync(item => item.Date, item => item.Count, cancellationToken);
        }

        if (canReadComments)
        {
            var statusCounts = await Comments
                .GroupBy(comment => comment.Status)
                .Select(group => new { Status = group.Key, Count = group.LongCount() })
                .ToDictionaryAsync(item => item.Status, item => item.Count, cancellationToken);

            response.TotalComments = statusCounts.Values.Sum();
            response.PendingComments = statusCounts.GetValueOrDefault("pending");
            var cutoff = period.Now.AddHours(-24);
            response.PendingOver24Hours = await Comments.LongCountAsync(
                comment => comment.Status == "pending" && comment.CreatedAt < cutoff, cancellationToken);
            response.ApprovedComments = statusCounts.GetValueOrDefault("approved");
            response.SpamComments = statusCounts.GetValueOrDefault("spam");
            response.RejectedComments = statusCounts.GetValueOrDefault("rejected");
            commentActivity = await Comments
                .Where(comment => comment.CreatedAt >= period.PreviousStart && comment.CreatedAt <= period.Now)
                .GroupBy(comment => comment.CreatedAt.AddHours(ReportPeriod.OffsetHours).Date)
                .Select(group => new { Date = group.Key, Count = group.LongCount() })
                .ToDictionaryAsync(item => item.Date, item => item.Count, cancellationToken);
        }

        if (canReadCategories || canReadTags || canReadSeries)
        {
            await PopulateTaxonomyAsync(
                response,
                topLimit,
                canReadPosts,
                canReadCategories,
                canReadTags,
                canReadSeries,
                cancellationToken);
        }

        var firstDate = period.Dates.First();
        response.PreviousTotals.PostCount = postActivity.Where(day => day.Key < firstDate).Sum(day => day.Value);
        response.PreviousTotals.ViewCount = viewActivity.Where(day => day.Key < firstDate).Sum(day => day.Value);
        response.PreviousTotals.CommentCount = commentActivity.Where(day => day.Key < firstDate).Sum(day => day.Value);
        foreach (var date in period.Dates)
        {
            response.Activity.Add(new DashboardActivityDay
            {
                Date = date.ToString("yyyy-MM-dd"),
                PostCount = postActivity.GetValueOrDefault(date),
                ViewCount = viewActivity.GetValueOrDefault(date),
                CommentCount = commentActivity.GetValueOrDefault(date)
            });
        }

        return ServiceResult<AdminContentDashboard>.Success(response);
    }

    private async Task PopulateViewRankingsAsync(
        AdminContentDashboard response, ReportPeriod period, int limit, CancellationToken cancellationToken)
    {
        var views = PostViews.Where(view => view.ViewedAt >= period.Start && view.ViewedAt <= period.Now)
            .GroupBy(view => view.PostId)
            .Select(group => new { PostId = group.Key, Count = group.LongCount() });
        var posts = from view in views
                    join post in Posts on view.PostId equals post.Id
                    select new { post.Id, post.Title, post.AuthorId, post.CategoryId, view.Count };

        response.PeriodPosts.AddRange(await posts.OrderByDescending(post => post.Count)
            .ThenBy(post => post.Id).Take(limit)
            .Select(post => new DashboardViewRanking { Id = post.Id, Name = post.Title, ViewCount = post.Count })
            .ToListAsync(cancellationToken));

        if (currentUser.HasPermission("users:1"))
        {
            var authors = posts.GroupBy(post => post.AuthorId)
                .Select(group => new { Id = group.Key, Count = group.Sum(post => post.Count) });
            response.PeriodAuthors.AddRange(await (
                from author in authors
                join user in unitOfWork.Users.Query().AsNoTracking() on author.Id equals user.Id
                orderby author.Count descending, author.Id
                select new DashboardViewRanking
                {
                    Id = author.Id,
                    Name = user.DisplayName == "" ? user.Username : user.DisplayName,
                    ViewCount = author.Count
                }).Take(limit).ToListAsync(cancellationToken));
        }

        if (response.CanReadCategories)
        {
            var categories = posts.Where(post => post.CategoryId.HasValue)
                .GroupBy(post => post.CategoryId!.Value)
                .Select(group => new { Id = group.Key, Count = group.Sum(post => post.Count) });
            response.PeriodCategories.AddRange(await (
                from item in categories
                join category in Categories on item.Id equals category.Id
                orderby item.Count descending, item.Id
                select new DashboardViewRanking { Id = item.Id, Name = category.Name, ViewCount = item.Count })
                .Take(limit).ToListAsync(cancellationToken));
        }
    }

    private async Task PopulatePostMetricsAsync(
        AdminContentDashboard response,
        ReportPeriod period,
        int topLimit,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statusCounts = await Posts
            .GroupBy(post => post.Status)
            .Select(group => new { Status = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.Status, item => item.Count, cancellationToken);

        response.TotalPosts = statusCounts.Values.Sum();
        // A scheduled post has the same status, but nobody can read it yet.
        response.PublishedPosts = await Posts.LongCountAsync(
            post => post.Status == "published" && (post.PublishedAt == null || post.PublishedAt <= DateTime.UtcNow),
            cancellationToken);
        response.DraftPosts = statusCounts.GetValueOrDefault("draft");
        response.ArchivedPosts = statusCounts.GetValueOrDefault("archived");
        response.FeaturedPosts = await Posts.LongCountAsync(post => post.IsFeatured, cancellationToken);
        response.PostsInPeriod = await Posts.LongCountAsync(
            post => post.CreatedAt >= period.Start && post.CreatedAt <= period.Now,
            cancellationToken);
        response.TotalViews = await Posts.SumAsync(
            post => (long?)post.ViewCount,
            cancellationToken) ?? 0;
        response.TotalSaves = await Posts.SumAsync(
            post => (long?)post.SaveCount,
            cancellationToken) ?? 0;
        response.AverageReadingMinutes = await Posts
            .Select(post => (double?)post.ReadingTimeMinutes)
            .AverageAsync(cancellationToken) ?? 0;

        var topPosts = await Posts
            .OrderByDescending(post => post.ViewCount)
            .ThenByDescending(post => post.SaveCount)
            .ThenByDescending(post => post.PublishedAt ?? post.CreatedAt)
            .Take(topLimit)
            .Select(post => new
            {
                post.Id,
                post.Title,
                post.Slug,
                post.Status,
                post.ViewCount,
                post.SaveCount,
                post.PublishedAt
            })
            .ToListAsync(cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        var topPostIds = topPosts.Select(post => post.Id).ToArray();
        Dictionary<long, long> commentCounts = !response.CanReadComments ? [] : await Comments
            .Where(comment => topPostIds.Contains(comment.PostId))
            .GroupBy(comment => comment.PostId)
            .Select(group => new { PostId = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.PostId, item => item.Count, cancellationToken);

        response.TopPosts.AddRange(topPosts.Select(post => new DashboardPostSummary
        {
            Id = post.Id,
            Title = post.Title,
            Slug = post.Slug,
            Status = post.Status,
            ViewCount = post.ViewCount,
            SaveCount = post.SaveCount,
            CommentCount = commentCounts.GetValueOrDefault(post.Id),
            PublishedAt = post.PublishedAt?.ToString("O") ?? string.Empty
        }));
    }

    private async Task PopulateTaxonomyAsync(
        AdminContentDashboard response,
        int topLimit,
        bool canReadPosts,
        bool canReadCategories,
        bool canReadTags,
        bool canReadSeries,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (canReadCategories)
        {
            var categories = await Categories
                .Select(category => new TaxonomyDefinition(category.Id, category.Name, category.IsActive))
                .ToListAsync(cancellationToken);

            response.TotalCategories = categories.LongCount();
            response.ActiveCategories = categories.LongCount(category => category.IsActive);
            if (canReadPosts)
            {
                var postCounts = await Posts
                    .Where(post => post.CategoryId.HasValue)
                    .GroupBy(post => post.CategoryId!.Value)
                    .Select(group => new { Id = group.Key, Count = group.LongCount() })
                    .ToDictionaryAsync(item => item.Id, item => item.Count, cancellationToken);

                response.TopCategories.AddRange(BuildTopTaxonomy(categories, postCounts, topLimit));
            }
        }

        if (canReadTags)
        {
            var tags = await Tags
                .Select(tag => new TaxonomyDefinition(tag.Id, tag.Name, tag.IsActive))
                .ToListAsync(cancellationToken);

            response.TotalTags = tags.LongCount();
            response.ActiveTags = tags.LongCount(tag => tag.IsActive);
            if (canReadPosts)
            {
                var postCounts = CountTaxonomyIds(await Posts
                    .Select(post => post.AllTagIdsJson)
                    .ToListAsync(cancellationToken));
                response.TopTags.AddRange(BuildTopTaxonomy(tags, postCounts, topLimit));
            }
        }

        if (canReadSeries)
        {
            var series = await Series
                .Select(item => new TaxonomyDefinition(item.Id, item.Title, item.IsActive))
                .ToListAsync(cancellationToken);

            response.TotalSeries = series.LongCount();
            response.ActiveSeries = series.LongCount(item => item.IsActive);
            if (canReadPosts)
            {
                var postCounts = CountTaxonomyIds(await Posts
                    .Select(post => post.AllSeriesIdsJson)
                    .ToListAsync(cancellationToken));
                response.TopSeries.AddRange(BuildTopTaxonomy(series, postCounts, topLimit));
            }
        }
    }

    private static IEnumerable<DashboardTaxonomySummary> BuildTopTaxonomy(
        IEnumerable<TaxonomyDefinition> taxonomy,
        IReadOnlyDictionary<long, long> postCounts,
        int topLimit) =>
        taxonomy
            .Select(item => new TaxonomyCount(item.Id, item.Name, postCounts.GetValueOrDefault(item.Id)))
            .OrderByDescending(item => item.PostCount)
            .ThenBy(item => item.Name, StringComparer.Ordinal)
            .Take(topLimit)
            .Select(ToSummary);

    private static Dictionary<long, long> CountTaxonomyIds(IEnumerable<string> jsonArrays)
    {
        var counts = new Dictionary<long, long>();

        foreach (var json in jsonArrays)
        {
            var seenInPost = new HashSet<long>();
            foreach (var id in ParseJsonArray<long>(json))
            {
                if (!seenInPost.Add(id))
                    continue;

                counts[id] = counts.GetValueOrDefault(id) + 1;
            }
        }

        return counts;
    }

    private static T[] ParseJsonArray<T>(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<T[]>(json, JsonSerializerOptions.Web) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static DashboardTaxonomySummary ToSummary(TaxonomyCount item) => new()
    {
        Id = item.Id,
        Name = item.Name,
        PostCount = item.PostCount
    };

    private sealed record TaxonomyDefinition(long Id, string Name, bool IsActive);

    private sealed record TaxonomyCount(long Id, string Name, long PostCount);
}
