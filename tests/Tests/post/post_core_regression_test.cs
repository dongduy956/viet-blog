using Contracts.Protos.Post;
using Post.Application.Interfaces;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Contracts.Common;
using Post.Application.Services;
using Post.Domain.Interfaces;
using Post.Infrastructure.Sinks;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace Tests;

[Collection("post_api")]
public class post_core_regression_test(host_post host)
{
    [Fact]
    public async Task authenticated_comment_keeps_identity_after_reload_and_for_export()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostService>();
        var post = (await posts.CreateAsync(new PostCreation
        {
            AuthorId = 1, Title = "Comment identity", Slug = $"core-{Guid.NewGuid():N}",
            Content = "Body", Status = "published"
        })).ShouldSucceed().Post;
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, "98765"),
                    new Claim(ClaimTypes.Name, "QA Reader"),
                    new Claim(ClaimTypes.Email, "reader@example.test")
                }, "test"))
            }
        };
        var service = new CommentService(scope.ServiceProvider.GetRequiredService<IPostUnitOfWork>(), new CurrentUser(accessor), new TestSiteSettings());
        var created = (await service.CreateAsync(new CommentCreation
        {
            PostId = post.Id, UserId = 123, Content = "Persist identity"
        }, 98765)).ShouldSucceed();
        database.ChangeTracker.Clear();
        var reloaded = (await service.ListAsync(new CommentParams { PostId = post.Id })).ShouldSucceed();
        var comment = Assert.Single(reloaded.Comments);
        Assert.Equal(created.Id, comment.Id);
        Assert.Equal(98765, comment.UserId);
        Assert.Equal("QA Reader", comment.AuthorName);
        var exported = (await service.ListAdminAsync(new AdminCommentParams { PostId = post.Id })).ShouldSucceed();
        Assert.Equal("reader@example.test", Assert.Single(exported.Comments).AuthorEmail);

        var reply = (await service.CreateAsync(new CommentCreation
        {
            PostId = post.Id,
            ParentId = created.Id,
            Content = "Reply to parent"
        }, 98765)).ShouldSucceed();
        database.ChangeTracker.Clear();
        var exportedReply = (await service.ListAdminAsync(
            new AdminCommentParams { PostId = post.Id })).ShouldSucceed()
            .Comments.Single(comment => comment.Id == reply.Id);
        Assert.Equal("Persist identity", exportedReply.ParentContent);
    }

    [Theory]
    [InlineData(false, null, "approved")]
    [InlineData(true, null, "pending")]
    [InlineData(true, "comments:1", "pending")]
    [InlineData(true, "comments:4", "approved")]
    public async Task comment_approval_setting_holds_back_everyone_but_moderators(
        bool approvalRequired, string? permission, string expected)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var post = await CreatePublishedPostAsync(scope.ServiceProvider);
        var service = CommentsAs(scope.ServiceProvider, permission,
            SiteSettings.Default with { CommentApprovalRequired = approvalRequired });

        var created = (await service.CreateAsync(
            new CommentCreation { PostId = post.Id, Content = "Hello" }, 98765)).ShouldSucceed();

        Assert.Equal(expected, created.Status);
        var visible = (await service.ListAsync(new CommentParams { PostId = post.Id })).ShouldSucceed();
        Assert.Equal(expected == "approved" ? 1 : 0, visible.Comments.Count);
    }

    [Fact]
    public async Task closed_comments_refuse_new_ones_and_keep_the_old_ones()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var post = await CreatePublishedPostAsync(scope.ServiceProvider);
        var creation = new CommentCreation { PostId = post.Id, Content = "Hello" };
        (await CommentsAs(scope.ServiceProvider, null, SiteSettings.Default).CreateAsync(creation, 98765)).ShouldSucceed();
        var closed = CommentsAs(scope.ServiceProvider, "comments:4", SiteSettings.Default with { CommentsEnabled = false });

        (await closed.CreateAsync(creation, 98765)).ShouldFail("Comments are currently closed");

        Assert.Single((await closed.ListAsync(new CommentParams { PostId = post.Id })).ShouldSucceed().Comments);
    }

    private static async Task<PostDto> CreatePublishedPostAsync(IServiceProvider services) =>
        (await services.GetRequiredService<IPostService>().CreateAsync(new PostCreation
        {
            AuthorId = 1, Title = "Comment settings", Slug = $"core-{Guid.NewGuid():N}", Content = "Body", Status = "published"
        })).ShouldSucceed().Post;

    private static CommentService CommentsAs(IServiceProvider services, string? permission, SiteSettings settings)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, "98765"), new(ClaimTypes.Name, "QA Reader")];
        if (permission != null) claims.Add(new Claim("perm", permission));
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) }
        };
        return new CommentService(services.GetRequiredService<IPostUnitOfWork>(), new CurrentUser(accessor),
            new TestSiteSettings { Value = settings });
    }

    [Fact]
    public async Task published_creation_summary_presence_and_slug_conflicts()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();
        var slug = $"core-{Guid.NewGuid():N}";
        var request = new PostCreation
        {
            AuthorId = 1, Title = "Regression", Slug = slug, Content = "Body",
            Summary = "Original summary", Status = "published"
        };
        var created = (await service.CreateAsync(request)).ShouldSucceed().Post;
        Assert.Equal("published", created.Status);
        Assert.False(string.IsNullOrEmpty(created.PublishedAt));
        await IndexPostsAsync(scope, created.Id);
        var publicPost = (await service.GetPublicAsync(new PostLookup { Slug = slug })).ShouldSucceed();
        Assert.Equal(created.Id, publicPost.Post.Id);
        var summarySearch = (await service.ListAsync(new PostParams
        {
            Search = "Original summary",
            Limit = 20
        })).ShouldSucceed();
        Assert.Contains(summarySearch.Posts, post => post.Id == created.Id);
        var unchanged = (await service.UpdateAsync(new PostUpdate { Id = created.Id })).ShouldSucceed();
        Assert.Equal("Original summary", unchanged.Post.Summary);
        var cleared = (await service.UpdateAsync(new PostUpdate { Id = created.Id, Summary = "" })).ShouldSucceed();
        Assert.Equal("", cleared.Post.Summary);
        Assert.False((await service.CreateAsync(request)).IsSuccess);
        var draft = (await service.CreateAsync(new PostCreation
        {
            AuthorId = 1, Title = "Draft", Slug = $"core-{Guid.NewGuid():N}", Content = "Body"
        })).ShouldSucceed().Post;
        Assert.Equal("draft", draft.Status);
        Assert.Empty(draft.PublishedAt);
        Assert.False((await service.UpdateAsync(new PostUpdate { Id = draft.Id, Slug = slug })).IsSuccess);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task user_catalog_uses_elasticsearch_and_preserves_transactional_metrics(bool saved)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();
        var userId = DateTime.UtcNow.Ticks;
        var now = DateTime.UtcNow.AddMinutes(-1);
        var posts = Enumerable.Range(0, 3).Select(index => new PostEntity
        {
            AuthorId = 1, Title = $"Transactional {index}", Slug = $"core-{Guid.NewGuid():N}",
            Content = "Body", Status = index == 2 ? "draft" : "published",
            PublishedAt = now, CreatedAt = now, UpdatedAt = now
        }).ToArray();
        database.Posts.AddRange(posts);
        await database.SaveChangesAsync();
        foreach (var post in posts)
        {
            database.SavedPosts.Add(new SavedPostEntity { UserId = userId, PostId = post.Id, SavedAt = now });
            database.PostViews.Add(new PostViewEntity
            {
                ViewerId = userId, PostId = post.Id, ViewedAt = now, ReadingProgress = 75
            });
        }
        await database.SaveChangesAsync();
        await IndexPostsAsync(scope, posts.Select(post => post.Id).ToArray());
        async Task<PostCatalog> Page(PublicPostParams query) =>
            (await service.ListPublicAsync(query, saved ? userId : null, saved ? null : userId)).ShouldSucceed();
        var first = await Page(new PublicPostParams { Limit = 1 });
        Assert.Equal(2, first.TotalCount);
        Assert.Equal(posts[1].Id, Assert.Single(first.Posts).Id);
        Assert.Equal(1, first.Posts[0].SaveCount);
        Assert.Equal(75, first.Posts[0].ReadingProgress);
        var second = await Page(new PublicPostParams { Limit = 1, After = first.After });
        Assert.Equal(posts[0].Id, Assert.Single(second.Posts).Id);
        var previous = await Page(new PublicPostParams { Limit = 1, Before = second.Before });
        Assert.Equal(first.Posts[0].Id, Assert.Single(previous.Posts).Id);
        database.SavedPosts.RemoveRange(database.SavedPosts.Where(item => item.UserId == userId));
        database.PostViews.RemoveRange(database.PostViews.Where(item => item.ViewerId == userId));
        await database.SaveChangesAsync();
        await IndexPostsAsync(scope, posts.Select(post => post.Id).ToArray());
        Assert.Empty((await Page(new PublicPostParams())).Posts);
    }

    private static async Task IndexPostsAsync(IServiceScope scope, params long[] postIds)
    {
        var searchService = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
        var events = postIds.Select(postId => new PostCdcEvent { PostId = postId }).ToArray();
        await searchService.IndexToElsAsync(await searchService.GetAggregateDataAsync(events));
        await searchService.RefreshAsync();
    }
}
