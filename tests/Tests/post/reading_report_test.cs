using Contracts.Protos.Post;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.DependencyInjection;
using Post.Application.Interfaces;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;

namespace Tests;

[Collection("post_api")]
public class reading_report_test(host_post host)
{
    [Fact]
    public async Task counts_readers_guests_and_finished_readings_inside_the_range()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var now = DateTime.UtcNow;
        var post = Published("Report");
        post.Views =
        [
            new PostViewEntity { ViewedAt = now.AddDays(-1), ViewerId = 7, ReadingProgress = 100 },
            new PostViewEntity { ViewedAt = now.AddDays(-1), ViewerId = 7, ReadingProgress = 50 },
            new PostViewEntity { ViewedAt = now.AddDays(-2) },
            new PostViewEntity { ViewedAt = now.AddDays(-20), ViewerId = 8, ReadingProgress = 100 }
        ];
        post.Comments = [new CommentEntity { Content = "a", Status = "approved", CreatedAt = now.AddDays(-1), UpdatedAt = now }];
        db.Posts.Add(post);
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<IPublicContentService>();

        var week = (await service.GetReadingReportAsync(new ReadingReportQuery
        {
            PostId = post.Id,
            From = now.AddDays(-7).ToTimestamp()
        })).ShouldSucceed();
        var all = (await service.GetReadingReportAsync(new ReadingReportQuery { PostId = post.Id })).ShouldSucceed();

        Assert.Equal((3, 2, 1, 1, 1), (week.Views, week.SignedInViews, week.GuestViews, week.SignedInReaders, week.CompletedViews));
        Assert.Equal((75d, 1, 0), (week.AverageProgress, week.Comments, week.Saves));
        Assert.Equal((4, 2), (all.Views, all.SignedInReaders));
    }

    [Fact]
    public async Task reversed_range_is_refused()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPublicContentService>();

        var result = await service.GetReadingReportAsync(new ReadingReportQuery
        {
            From = DateTime.UtcNow.ToTimestamp(),
            To = DateTime.UtcNow.AddDays(-1).ToTimestamp()
        });

        Assert.Equal(400, result.Errors[0].StatusCode);
    }

    [Fact]
    public async Task own_comments_are_listed_newest_first_with_their_status()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var userId = Random.Shared.NextInt64(1_000_000, long.MaxValue);
        var now = DateTime.UtcNow;
        var post = Published("Mine");
        post.Comments =
        [
            new CommentEntity { UserId = userId, Content = "old", Status = "rejected", CreatedAt = now.AddDays(-2), UpdatedAt = now },
            new CommentEntity { UserId = userId, Content = "new", Status = "approved", CreatedAt = now.AddDays(-1), UpdatedAt = now },
            new CommentEntity { UserId = userId + 1, Content = "other", Status = "approved", CreatedAt = now, UpdatedAt = now }
        ];
        db.Posts.Add(post);
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<ICommentService>();

        var mine = (await service.ListMineAsync(new MyCommentsQuery(), userId)).ShouldSucceed();
        var guest = await service.ListMineAsync(new MyCommentsQuery(), 0);

        Assert.Equal(2, mine.TotalCount);
        Assert.Equal([("new", "approved"), ("old", "rejected")], mine.Comments.Select(item => (item.Content, item.Status)));
        Assert.Equal((post.Title, post.Slug), (mine.Comments[0].PostTitle, mine.Comments[0].PostSlug));
        Assert.Equal(401, guest.Errors[0].StatusCode);
    }

    [Fact]
    public async Task comments_can_start_with_the_newest_and_those_on_deleted_posts_are_not_counted()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var now = DateTime.UtcNow;
        const long userId = 994050;
        CommentEntity Comment(string content, int daysAgo) => new()
        {
            UserId = userId, Content = content, Status = "approved", CreatedAt = now.AddDays(-daysAgo), UpdatedAt = now
        };
        var post = Published("Ordered");
        post.Comments = [Comment("old", 3), Comment("middle", 2), Comment("new", 1)];
        var deleted = Published("Deleted");
        deleted.DeletedAt = now;
        deleted.Comments = [Comment("gone", 1)];
        db.Posts.AddRange(post, deleted);
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<ICommentService>();
        async Task<IEnumerable<string>> ListAsync(CommentParams request) =>
            (await service.ListAsync(request)).ShouldSucceed().Comments.Select(comment => comment.Content);

        Assert.Equal(["old", "middle"], await ListAsync(new CommentParams { PostId = post.Id, Limit = 2 }));
        Assert.Equal(["new", "middle"], await ListAsync(new CommentParams { PostId = post.Id, Limit = 2, NewestFirst = true }));
        var mine = (await service.ListMineAsync(new MyCommentsQuery(), userId)).ShouldSucceed();
        Assert.Equal((3, 3), (mine.TotalCount, mine.Comments.Count));
    }

    private static PostEntity Published(string title) => new()
    {
        AuthorId = 994002,
        Title = title,
        Slug = "reading-report-" + Guid.NewGuid().ToString("N"),
        Content = "Content",
        Status = "published",
        PublishedAt = DateTime.UtcNow.AddDays(-30)
    };
}
