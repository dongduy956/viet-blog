using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Assistant.Application.Tools.Posts;
using Contracts.Protos.Auth;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Me;

public sealed record MyProfile(
    string Name, string Username, string Email, bool EmailConfirmed, string Bio, string JoinedAt, string LastSignInAt,
    long Followers, long Following, IReadOnlyList<string> Roles, bool FullAccess, IReadOnlyList<string> Permissions);

public sealed record LibraryItem(string Title, string Url, string Category, long ReadingMinutes, int? ProgressPercent, string At);

public sealed record ReadingFigures(
    int Days, long PostsRead, long PostsFinished, long ReadingMinutes, long PreviousPostsRead, long PreviousReadingMinutes,
    long SavedInPeriod, long SavedInTotal, long Comments, IReadOnlyList<ReadingTopic> Categories, IReadOnlyList<ReadingDayItem> ActiveDays);

public sealed record ReadingTopic(string Name, long Posts);

public sealed record ReadingDayItem(string Date, long Posts, long Minutes);

public sealed record MyComment(string Post, string Url, string Text, string Status, string WrittenAt);

public sealed record MyPost(string Title, string Url, string Status, string Category, string PublishedAt, string UpdatedAt, long Views, long Saves);

public sealed record MySubscription(string Channel, bool Active, string SubscribedAt, string UnsubscribedAt);

/// <summary>Answers about the person asking. The owning services read who that is from the token, never from an argument.</summary>
[McpServerToolType]
public sealed class MyTools(
    UserGrpcService.UserGrpcServiceClient users,
    PostGrpcService.PostGrpcServiceClient posts,
    NotificationGrpcService.NotificationGrpcServiceClient notifications,
    TimeProvider time,
    ToolContext context)
{
    private static readonly (long Bit, string Name)[] Actions =
        [(1, "read"), (2, "create"), (4, "update"), (8, "delete"), (16, "publish")];

    [McpServerTool(Name = "my_profile", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("The account of the person asking: name, username, shortened e-mail, join date, last sign-in, followers, roles and " +
        "permissions. Use for \"who am I\", \"my account\", \"my role\", \"what am I allowed to do\" (\"tài khoản của mình\", \"mình có quyền gì\").")]
    public async Task<ToolResult<MyProfile>> ProfileAsync(CancellationToken cancellationToken = default)
    {
        var user = await ToolCall.RunAsync(users.GetCurrentUserAsync(new CurrentUserParams(), cancellationToken: cancellationToken));
        var profile = await ToolCall.FindAsync(users.GetPublicUserAsync(
            new PublicUserLookup { Id = user.Id }, cancellationToken: cancellationToken));
        var permissions = context.User.Permissions.Select(permission => permission.Split(':'))
            .Where(parts => parts.Length == 2 && long.TryParse(parts[1], out var mask) && mask > 0)
            .Select(parts => $"{parts[0]}: {string.Join(", ", Actions.Where(action => (long.Parse(parts[1]) & action.Bit) != 0).Select(action => action.Name))}")
            .ToList();
        var item = new MyProfile(
            PersonalData.Redact(user.DisplayName), PersonalData.Redact(user.Username), PersonalData.MaskEmail(user.Email),
            user.IsEmailConfirmed, PersonalData.Redact(user.Bio, 500), VietnamTime.Text(user.CreatedAt), VietnamTime.Text(user.LastLoginAt),
            profile?.FollowerCount ?? 0, profile?.FollowingCount ?? 0, user.Roles.Select(role => role.Name).ToList(),
            context.User.GrantAllPermissions, permissions);
        return new([item], [Link("Trang cá nhân", "My profile", "/ca-nhan")]);
    }

    [McpServerTool(Name = "my_library", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Posts the person asking has saved, opened before, or started and not finished. Use for \"my saved posts\" " +
        "(\"bài mình đã lưu\"), \"what did I read\" (\"lịch sử đọc\") and \"what was I reading\" (\"đọc dở\").")]
    public async Task<ToolResult<LibraryItem>> LibraryAsync(
        [Description("saved; history = posts opened before, latest first; unfinished = started but not read to the end. at is when it was saved or last opened.")]
        [AllowedValues("saved", "history", "unfinished")]
        string kind = "saved",
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(kind, "kind", "saved", "history", "unfinished");
        var culture = context.Culture;
        if (kind == "unfinished")
        {
            var dashboard = await ToolCall.RunAsync(posts.GetReaderDashboardAsync(
                new ReaderDashboardQuery { Days = 90 }, cancellationToken: cancellationToken));
            var unfinished = dashboard.UnfinishedPosts.Select(post => new LibraryItem(
                post.Title, SiteLookup.PostUrl(post.Slug), string.Empty, 0, post.ReadingProgress, VietnamTime.Text(post.OccurredAt))).ToList();
            return new(unfinished, unfinished.Select(item => new ToolReference(item.Title, item.Url,
                ToolText.Pick($"Đã đọc {item.ProgressPercent}%", $"{item.ProgressPercent}% read", culture))).ToList())
            {
                Note = "The three most recent unfinished posts of the last 90 days."
            };
        }

        var request = new UserPostParams { Limit = ToolInput.Limit(limit) };
        var catalog = await ToolCall.RunAsync(kind == "saved"
            ? posts.ListSavedPostsAsync(request, cancellationToken: cancellationToken)
            : posts.ListReadingHistoryAsync(request, cancellationToken: cancellationToken));
        var items = catalog.Posts.Select(post => new LibraryItem(
            post.Title, SiteLookup.PostUrl(post.Slug), post.Category?.Name ?? string.Empty, post.ReadingTimeMinutes,
            kind == "history" ? post.ReadingProgress : null, VietnamTime.Text(post.ActivityAt))).ToList();
        return new(items, items.Select(item => new ToolReference(item.Title, item.Url, item.ProgressPercent is { } progress
            ? ToolText.Pick($"Đã đọc {progress}%", $"{progress}% read", culture)
            : ToolText.Pick($"{item.ReadingMinutes} phút đọc", $"{item.ReadingMinutes} min read", culture))).ToList())
        {
            Total = catalog.TotalCount
        };
    }

    [McpServerTool(Name = "my_reading_stats", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Reading statistics of the person asking: posts read and finished, minutes, favourite categories and active days, compared " +
        "with the period before. Use for \"how much did I read\" (\"mình đọc bao nhiêu bài\", \"thống kê đọc của mình\").")]
    public async Task<ToolResult<ReadingFigures>> ReadingStatsAsync(
        [Description("Days counted back from today, 1 to 90. 7 = this week, 30 = this month.")] int days = 30,
        CancellationToken cancellationToken = default)
    {
        var period = Math.Clamp(days, 1, 90);
        var dashboard = await ToolCall.RunAsync(posts.GetReaderDashboardAsync(
            new ReaderDashboardQuery { Days = period }, cancellationToken: cancellationToken));
        var item = new ReadingFigures(
            period, dashboard.ReadCount, dashboard.CompletedCount, dashboard.ReadingMinutes,
            dashboard.PreviousReadCount, dashboard.PreviousReadingMinutes, dashboard.NewSavedCount, dashboard.SavedCount,
            dashboard.ApprovedComments + dashboard.PendingComments,
            dashboard.Categories.Select(category => new ReadingTopic(category.Name, category.PostCount)).ToList(),
            dashboard.Days.Where(day => day.PostCount > 0)
                .Select(day => new ReadingDayItem(day.Date, day.PostCount, day.ReadingMinutes)).ToList());
        return new([item], [Link("Thống kê đọc", "Reading dashboard", "/dashboard")])
        {
            Note = $"Covers the last {period} days, not the calendar week or month."
        };
    }

    [McpServerTool(Name = "my_follows", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Authors the person asking follows, or people who follow them. Use for \"who do I follow\" (\"mình đang theo dõi ai\") " +
        "and \"who follows me\" (\"ai theo dõi mình\").")]
    public async Task<ToolResult<FollowItem>> FollowsAsync(
        [Description("following = people I follow; followers = people who follow me")]
        [AllowedValues("following", "followers")]
        string kind = "following",
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(kind, "kind", "following", "followers");
        var catalog = await ToolCall.RunAsync(kind == "following"
            ? users.ListFollowingUsersAsync(new FollowingQuery { Limit = ToolInput.Limit(limit) }, cancellationToken: cancellationToken)
            : users.ListFollowersAsync(new FollowerQuery { Limit = ToolInput.Limit(limit) }, cancellationToken: cancellationToken));
        var items = catalog.Users.Select(user => new FollowItem(SiteLookup.NameOf(user), SiteLookup.UrlOf(user), user.FollowerCount)).ToList();
        return new(items, items.Select(item => new ToolReference(item.Name, item.Url, ToolText.Count(
            item.Followers, "người theo dõi", item.Followers == 1 ? "follower" : "followers", context.Culture))).ToList())
        {
            Total = catalog.TotalCount
        };
    }

    [McpServerTool(Name = "my_comments", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Comments written by the person asking, newest first, with the post and the moderation status. Use for \"my comments\" " +
        "(\"bình luận của mình\") and \"was my comment approved\" (\"bình luận của mình được duyệt chưa\").")]
    public async Task<ToolResult<MyComment>> CommentsAsync(
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var catalog = await ToolCall.RunAsync(posts.ListMyCommentsAsync(
            new MyCommentsQuery { Limit = ToolInput.Limit(limit) }, cancellationToken: cancellationToken));
        var items = catalog.Comments.Select(comment => new MyComment(
            comment.PostTitle, SiteLookup.PostUrl(comment.PostSlug), PersonalData.Redact(comment.Content, 300),
            comment.Status, VietnamTime.Text(comment.CreatedAt))).ToList();
        return new(items, items.DistinctBy(item => item.Url).Select(item => new ToolReference(item.Post, item.Url, string.Empty)).ToList())
        {
            Total = catalog.TotalCount,
            Note = "Only approved comments are visible to other readers."
        };
    }

    [McpServerTool(Name = "my_posts", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Posts written by the person asking, with status, views and saves. Use for \"my posts\" (\"bài mình viết\"), \"how are my " +
        "posts doing\" and \"my drafts\" (\"bài nháp của mình\").")]
    public async Task<ToolResult<MyPost>> PostsAsync(
        [Description("any, published, draft or archived")]
        [AllowedValues("any", "published", "draft", "archived")]
        string status = "any",
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(status, "status", "any", "published", "draft", "archived");
        // Drafts are only served to staff; everybody else sees what the public sees.
        var isStaff = context.CanRead("posts");
        PostCatalog catalog;
        if (isStaff)
        {
            var request = new PostParams { AuthorIds = { context.User.UserId }, Limit = ToolInput.Limit(limit) };
            if (status != "any") request.Statuses.Add(status);
            catalog = await ToolCall.RunAsync(posts.ListPostsAsync(request, cancellationToken: cancellationToken));
        }
        else
        {
            catalog = await ToolCall.RunAsync(posts.ListPublicPostsAsync(new PublicPostParams
            {
                AuthorId = context.User.UserId,
                Limit = ToolInput.Limit(limit)
            }, cancellationToken: cancellationToken));
        }

        var overview = await ToolCall.RunAsync(posts.GetContentOverviewAsync(
            new ContentOverviewQuery { AuthorId = context.User.UserId }, cancellationToken: cancellationToken));
        var items = catalog.Posts.Select(post => new MyPost(
            post.Title, PostState.Of(post, time) == "published" ? SiteLookup.PostUrl(post.Slug) : $"/admin/posts/{post.Id}", PostState.Of(post, time),
            post.Category?.Name ?? string.Empty, VietnamTime.Text(post.PublishedAt), VietnamTime.Text(post.UpdatedAt),
            post.ViewCount, post.SaveCount)).ToList();
        return new(items, items.Select(item => new ToolReference(item.Title, item.Url, ToolText.Views(item.Views, "all", context.Culture))).ToList())
        {
            Total = catalog.TotalCount,
            Note = ToolText.Notes($"All published posts of this person together have {overview.TotalViews} views.", isStaff ? null : "Only published posts can be looked up: this account has no read permission on posts.")
        };
    }

    [McpServerTool(Name = "my_subscriptions", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Whether the person asking gets the e-mail newsletter and Telegram notifications, and since when. Use for \"am I " +
        "subscribed\" (\"mình đã đăng ký nhận tin chưa\", \"đã kết nối Telegram chưa\").")]
    public async Task<ToolResult<MySubscription>> SubscriptionsAsync(CancellationToken cancellationToken = default)
    {
        var newsletterCall = ToolCall.RunAsync(notifications.GetMyNewsletterSubscriptionAsync(
            new MyNewsletterQuery(), cancellationToken: cancellationToken));
        var telegram = await ToolCall.RunAsync(notifications.GetTelegramAccountAsync(
            new TelegramAccountTarget(), cancellationToken: cancellationToken));
        var newsletter = await newsletterCall;
        return new(
        [
            new MySubscription("newsletter", newsletter.IsSubscribed,
                VietnamTime.Text(newsletter.SubscribedAt), VietnamTime.Text(newsletter.UnsubscribedAt)),
            new MySubscription("telegram", telegram.IsConnected && telegram.IsActive,
                VietnamTime.Text(telegram.SubscribedAt), VietnamTime.Text(telegram.UnsubscribedAt))
        ], [Link("Trang cá nhân", "My profile", "/ca-nhan")]);
    }

    private ToolReference Link(string vietnamese, string english, string url) =>
        new(ToolText.Pick(vietnamese, english, context.Culture), url, string.Empty);
}

public sealed record FollowItem(string Name, string Url, long Followers);
