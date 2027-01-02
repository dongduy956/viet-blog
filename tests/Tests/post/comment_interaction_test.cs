using System.Security.Claims;
using Contracts.Common;
using Contracts.Events;
using Contracts.Protos.Post;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Post.Application.Services;
using Post.Domain.Entities;
using Post.Domain.Interfaces;
using Post.Infrastructure.Persistence;

namespace Tests;

/// <summary>What readers do with comments, and who is told about it.</summary>
[Collection("post_api")]
public sealed class comment_interaction_test(host_post host)
{
    private const long Author = 5001;
    private const long Reader = 5002;
    private const long Other = 5003;

    private PostGrpcService.PostGrpcServiceClient Client => new(GrpcChannel.ForAddress(
        "http://localhost", new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() }));

    [Fact]
    public async Task replies_stay_in_one_thread_under_the_first_comment()
    {
        var post = await AddPostAsync();
        var first = await CommentAsync(post.Id, "First", Reader);
        var reply = await CommentAsync(post.Id, "Reply", Other, first);
        var answer = await CommentAsync(post.Id, "Answer", Reader, reply);

        var page = await Client.ListCommentsAsync(new CommentParams { PostId = post.Id, Threaded = true });

        var thread = Assert.Single(page.Comments);
        Assert.Equal((first, 3L), (thread.Id, page.TotalCount));
        Assert.Equal([reply, answer], thread.Replies.Select(comment => comment.Id));
        Assert.All(thread.Replies, comment => Assert.Equal(first, comment.ParentId));
    }

    [Fact]
    public async Task replies_survive_the_comment_they_answer()
    {
        var post = await AddPostAsync();
        var first = await CommentAsync(post.Id, "Private words", Reader);
        var reply = await CommentAsync(post.Id, "Reply", Other, first);

        Assert.Equal(404, (await Client.DeleteMyCommentAsync(new CommentLookup { Id = first }, As(Other))).Result?.StatusCode);
        Assert.True((await Client.DeleteMyCommentAsync(new CommentLookup { Id = first }, As(Reader))).Success);

        var thread = Assert.Single((await Client.ListCommentsAsync(new CommentParams { PostId = post.Id, Threaded = true })).Comments);
        Assert.Equal((true, "", "", 0L), (thread.IsRemoved, thread.Content, thread.AuthorName, thread.UserId));
        Assert.Equal(reply, Assert.Single(thread.Replies).Id);

        await Client.DeleteMyCommentAsync(new CommentLookup { Id = reply }, As(Other));
        Assert.Empty((await Client.ListCommentsAsync(new CommentParams { PostId = post.Id, Threaded = true })).Comments);
    }

    [Fact]
    public async Task only_the_writer_edits_a_comment()
    {
        var post = await AddPostAsync();
        var id = await CommentAsync(post.Id, "Before", Reader);

        var refused = await Client.UpdateMyCommentAsync(new CommentEdit { Id = id, Content = "Taken over" }, As(Other));
        var empty = await Client.UpdateMyCommentAsync(new CommentEdit { Id = id, Content = "  " }, As(Reader));
        var edited = await Client.UpdateMyCommentAsync(new CommentEdit { Id = id, Content = " After " }, As(Reader));

        Assert.Equal(404, refused.Result?.StatusCode);
        Assert.Equal(400, empty.Result?.StatusCode);
        Assert.Equal("After", edited.Comment.Content);
        Assert.NotEmpty(edited.Comment.EditedAt);
    }

    [Fact]
    public async Task rejected_comment_cannot_be_edited_back_online()
    {
        var post = await AddPostAsync();
        var id = await CommentAsync(post.Id, "Advert", Reader);
        await Client.UpdateCommentStatusAsync(new CommentStatusUpdate { Id = id, Status = "spam" }, TestAccessToken.Headers("comments:4"));

        Assert.Equal(404, (await Client.UpdateMyCommentAsync(new CommentEdit { Id = id, Content = "Again" }, As(Reader))).Result?.StatusCode);
    }

    [Fact]
    public async Task each_person_likes_a_comment_once()
    {
        var post = await AddPostAsync();
        var id = await CommentAsync(post.Id, "Nice", Reader);

        await Client.LikeCommentAsync(new CommentLookup { Id = id }, As(Other));
        var twice = await Client.LikeCommentAsync(new CommentLookup { Id = id }, As(Other));
        var mine = Assert.Single((await Client.ListCommentsAsync(new CommentParams { PostId = post.Id }, As(Other))).Comments);
        var guest = Assert.Single((await Client.ListCommentsAsync(new CommentParams { PostId = post.Id })).Comments);
        var removed = await Client.UnlikeCommentAsync(new CommentLookup { Id = id }, As(Other));

        Assert.Equal((1L, true), (twice.LikeCount, twice.Liked));
        Assert.Equal((1L, true), (mine.LikeCount, mine.Liked));
        Assert.Equal((1L, false), (guest.LikeCount, guest.Liked));
        Assert.Equal((0L, false), (removed.LikeCount, removed.Liked));
    }

    [Fact]
    public async Task moderators_see_reports_until_they_decide()
    {
        var moderator = TestAccessToken.Headers("comments:5");
        var post = await AddPostAsync();
        var id = await CommentAsync(post.Id, "Rude", Reader);
        await CommentAsync(post.Id, "Fine", Reader);

        Assert.Equal(400, (await Client.ReportCommentAsync(new CommentReport { Id = id }, As(Other))).Result?.StatusCode);
        await Client.ReportCommentAsync(new CommentReport { Id = id, Reason = "Insult" }, As(Other));
        await Client.ReportCommentAsync(new CommentReport { Id = id, Reason = "Insult, again" }, As(Other));
        var query = new AdminCommentParams { PostId = post.Id, Reported = true };
        var reported = Assert.Single((await Client.ListAdminCommentsAsync(query, moderator)).Comments);

        Assert.Equal((id, 1L, "Insult, again"), (reported.Id, reported.ReportCount, Assert.Single(reported.ReportReasons)));
        Assert.All((await Client.ListCommentsAsync(new CommentParams { PostId = post.Id })).Comments,
            comment => Assert.Equal(0, comment.ReportCount));

        await Client.UpdateCommentStatusAsync(new CommentStatusUpdate { Id = id, Status = "approved" }, moderator);
        Assert.Empty((await Client.ListAdminCommentsAsync(query, moderator)).Comments);
    }

    [Theory]
    [InlineData(false, "", "approved")]
    [InlineData(true, "", "pending")]
    [InlineData(true, "comments:4", "approved")]
    public async Task new_and_edited_comments_wait_when_the_site_asks_for_approval(bool required, string permission, string status)
    {
        var post = await AddPostAsync();
        await using var scope = host.Host.Services.CreateAsyncScope();
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Reader.ToString()) };
        if (permission.Length > 0) claims.Add(new Claim("perm", permission));
        var service = new CommentService(
            scope.ServiceProvider.GetRequiredService<IPostUnitOfWork>(),
            new CurrentUser(new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) }
            }),
            new TestSiteSettings { Value = SiteSettings.Default with { CommentApprovalRequired = required } });
        var old = await CommentAsync(post.Id, "Old", Reader);

        var created = (await service.CreateAsync(new CommentCreation { PostId = post.Id, Content = "New" }, Reader)).ShouldSucceed();
        var edited = (await service.UpdateMineAsync(new CommentEdit { Id = old, Content = "Edited" }, Reader)).ShouldSucceed();

        Assert.Equal((status, status), (created.Status, edited.Comment.Status));
    }

    [Fact]
    public async Task readers_are_told_once_about_replies_comments_and_new_posts()
    {
        var post = await AddPostAsync();
        var first = await CommentAsync(post.Id, "First", Reader);
        var reply = await CommentAsync(post.Id, "Reply", Other, first);
        await CommentAsync(post.Id, "My own post", Author);
        var scheduled = await AddPostAsync(DateTime.UtcNow.AddHours(1));
        var news = new News();

        await SendAsync(news, 9);
        await SendAsync(news, 9);

        var aboutPost = news.Sent.Where(item => item.Url.StartsWith($"/posts/{post.Slug}")).ToArray();
        Assert.Equal(
        [
            (UserNotificationKinds.PostComment, Author, $"/posts/{post.Slug}#comment-{first}"),
            (UserNotificationKinds.CommentReply, Reader, $"/posts/{post.Slug}#comment-{reply}"),
            (UserNotificationKinds.PostComment, Author, $"/posts/{post.Slug}#comment-{reply}"),
            (UserNotificationKinds.FollowedPost, 9L, $"/posts/{post.Slug}")
        ], aboutPost.Select(item => (item.Kind, item.RecipientIds.Single(), item.Url)));
        Assert.DoesNotContain(news.Sent, item => item.Url == $"/posts/{scheduled.Slug}");
    }

    [Fact]
    public async Task replies_to_replies_and_likes_notify_only_the_direct_recipient()
    {
        var post = await AddPostAsync();
        var first = await CommentAsync(post.Id, "First", Reader);
        var reply = await CommentAsync(post.Id, "Reply", Other, first);
        var answer = await CommentAsync(post.Id, "Answer", Reader, reply);
        await Client.LikeCommentAsync(new CommentLookup { Id = reply }, As(Other));
        await Client.LikeCommentAsync(new CommentLookup { Id = reply }, As(Reader));
        await Client.LikeCommentAsync(new CommentLookup { Id = first }, As(Other));
        await Client.UnlikeCommentAsync(new CommentLookup { Id = first }, As(Other));

        var news = new News();
        await SendAsync(news, 9);
        await SendAsync(news, 9);

        var direct = Assert.Single(news.Sent, item => item.EventId == $"comment-{answer}-reply");
        Assert.Equal(Other, Assert.Single(direct.RecipientIds));
        var like = Assert.Single(news.Sent, item => item.Kind == UserNotificationKinds.CommentLike &&
            item.Url.StartsWith($"/posts/{post.Slug}#"));
        Assert.Equal(Other, Assert.Single(like.RecipientIds));
        Assert.Equal($"/posts/{post.Slug}#comment-{reply}", like.Url);
    }

    [Fact]
    public async Task hidden_posts_do_not_generate_comment_or_like_notifications()
    {
        var post = await AddPostAsync();
        var comment = await CommentAsync(post.Id, "First", Reader);
        await Client.LikeCommentAsync(new CommentLookup { Id = comment }, As(Other));
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        await db.Posts.Where(row => row.Id == post.Id).ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "draft"));
        var news = new News();
        await SendAsync(news, 9);
        Assert.DoesNotContain(news.Sent, item => item.Url.StartsWith($"/posts/{post.Slug}"));
    }

    [Fact]
    public async Task news_is_sent_later_when_sending_fails()
    {
        var post = await AddPostAsync();
        var news = new News { Fails = true };

        await Assert.ThrowsAsync<InvalidOperationException>(() => SendAsync(news, 9));
        news.Fails = false;
        await SendAsync(news, 9);

        Assert.Single(news.Sent, item => item.Url == $"/posts/{post.Slug}");
    }

    [Fact]
    public async Task forgotten_reader_leaves_only_nameless_comments()
    {
        const long leaving = 5010;
        var post = await AddPostAsync();
        var id = await CommentAsync(post.Id, "Stays", leaving);
        var liked = await CommentAsync(post.Id, "Other", Other);
        await Client.SavePostAsync(new PostTarget { Id = post.Id }, As(leaving));
        await Client.LikeCommentAsync(new CommentLookup { Id = liked }, As(leaving));
        await Client.RecordPostViewAsync(new PostTarget { Id = post.Id }, As(leaving));

        Assert.True((await Client.ForgetMeAsync(new ForgetMeRequest(), As(leaving))).Success);

        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var comment = await db.Comments.SingleAsync(item => item.Id == id);
        Assert.Equal(("Stays", null, null), (comment.Content, comment.UserId, comment.AuthorEmail));
        Assert.False(await db.SavedPosts.AnyAsync(item => item.UserId == leaving));
        Assert.False(await db.CommentLikes.AnyAsync(item => item.UserId == leaving));
        Assert.False(await db.PostViews.AnyAsync(item => item.ViewerId == leaving));
        Assert.True(await db.PostViews.AnyAsync(item => item.PostId == post.Id));
    }

    private static Grpc.Core.Metadata As(long user) => TestAccessToken.Headers(userId: user);

    private async Task<long> CommentAsync(long post, string content, long user, long parent = 0)
    {
        var created = await Client.CreateCommentAsync(
            new CommentCreation { PostId = post, Content = content, ParentId = parent }, As(user));
        Assert.Null(created.Result);
        return created.Id;
    }

    private async Task<PostEntity> AddPostAsync(DateTime? publishedAt = null)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var now = DateTime.UtcNow.AddMinutes(-1);
        var post = new PostEntity
        {
            AuthorId = Author, Title = "Talk", Slug = $"talk-{Guid.NewGuid():N}", Content = "Body", Status = "published",
            PublishedAt = publishedAt ?? now, CreatedAt = now, UpdatedAt = now
        };
        db.Posts.Add(post);
        await db.SaveChangesAsync();
        return post;
    }

    private async Task SendAsync(News news, long follower)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = new ReaderNotificationService(
            scope.ServiceProvider.GetRequiredService<IPostUnitOfWork>(), new TestExportRelationResolver(),
            new Followers(follower), news);
        // Other tests of this collection leave news behind as well.
        for (var round = 0; round < 20; round++) await service.SendDueAsync();
    }

    private sealed class Followers(long follower) : IFollowerDirectory
    {
        public async IAsyncEnumerable<IReadOnlyList<long>> GetFollowerIdsAsync(
            long authorId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return [follower];
        }
    }

    private sealed class News : IReaderNotificationPublisher
    {
        public bool Fails { get; set; }
        public List<UserNotificationEvent> Sent { get; } = [];

        public Task PublishAsync(UserNotificationEvent notification, CancellationToken cancellationToken = default)
        {
            if (Fails) throw new InvalidOperationException("Kafka is down");
            Sent.Add(notification);
            return Task.CompletedTask;
        }
    }
}
