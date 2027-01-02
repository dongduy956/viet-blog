using Contracts.Protos.Post;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;

namespace Tests;

/// <summary>Calls the real Post host with signed tokens or as a guest.</summary>
[Collection("post_api")]
public sealed class post_access_control_test(host_post host)
{
    private const string PublishRequired = "publish_permission_required";

    private PostGrpcService.PostGrpcServiceClient Client => new(GrpcChannel.ForAddress(
        "http://localhost", new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() }));

    // The admin form sends no author, and nobody may publish in the name of someone else.
    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public async Task new_post_belongs_to_the_signed_in_person(long requestedAuthor)
    {
        var created = await Client.CreatePostAsync(new PostCreation
        {
            AuthorId = requestedAuthor, Title = "Author", Slug = $"author-{Guid.NewGuid():N}", Content = "Body"
        }, TestAccessToken.Headers("posts:2"));

        Assert.Null(created.Result);
        Assert.Equal(TestAccessToken.UserId, created.Post.AuthorId);
    }

    [Theory]
    [InlineData("posts:2", "", null)]
    [InlineData("posts:2", "draft", null)]
    [InlineData("posts:2", "published", PublishRequired)]
    [InlineData("posts:2", " Published ", PublishRequired)]
    [InlineData("posts:2", "archived", PublishRequired)]
    [InlineData("posts:18", "published", null)]
    [InlineData(TestAccessToken.FullAccess, "published", null)]
    public async Task new_post_goes_online_only_with_the_publish_permission(
        string permissions, string status, string? expectedError)
    {
        var slug = $"publish-{Guid.NewGuid():N}";

        var created = await Client.CreatePostAsync(
            new PostCreation { Title = "Publish", Slug = slug, Content = "Body", Status = status },
            TestAccessToken.Headers(permissions));

        Assert.Equal(expectedError, created.Result?.Errors.Single().Code);
        await using var scope = host.Host.Services.CreateAsyncScope();
        Assert.Equal(expectedError == null, await scope.ServiceProvider.GetRequiredService<PostDbContext>()
            .Posts.AnyAsync(post => post.Slug == slug));
    }

    [Theory]
    [InlineData("posts:4", "draft", "published", PublishRequired)]
    [InlineData("posts:4", "published", "draft", PublishRequired)]
    [InlineData("posts:4", "published", "archived", PublishRequired)]
    [InlineData("posts:4", "archived", "draft", PublishRequired)]
    [InlineData("posts:4", "draft", "draft", null)]
    [InlineData("posts:4", "published", "published", null)]
    [InlineData("posts:4", "published", "", null)]
    [InlineData("posts:20", "draft", "published", null)]
    [InlineData("posts:20", "published", "draft", null)]
    [InlineData(TestAccessToken.FullAccess, "draft", "published", null)]
    public async Task status_of_a_post_changes_only_with_the_publish_permission(
        string permissions, string current, string requested, string? expectedError)
    {
        var id = await AddPostWithCommentAsync(current);

        var updated = await Client.UpdatePostAsync(
            new PostUpdate { Id = id, Title = "Edited", Status = requested }, TestAccessToken.Headers(permissions));

        Assert.Equal(expectedError, updated.Result?.Errors.Single().Code);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var saved = await scope.ServiceProvider.GetRequiredService<PostDbContext>().Posts.SingleAsync(post => post.Id == id);
        Assert.Equal(
            expectedError != null ? ("Access", current) : ("Edited", requested.Length > 0 ? requested : current),
            (saved.Title, saved.Status));
    }

    [Fact]
    public async Task email_of_a_commenter_is_shown_only_to_staff()
    {
        var post = await AddPostWithCommentAsync("published");

        var guest = await Client.ListCommentsAsync(new CommentParams { PostId = post });
        var staff = await Client.ListAdminCommentsAsync(
            new AdminCommentParams { PostId = post }, TestAccessToken.Headers("comments:1"));

        var shown = Assert.Single(guest.Comments);
        Assert.Equal(("Reader", string.Empty), (shown.AuthorName, shown.AuthorEmail));
        Assert.Equal("reader@example.test", Assert.Single(staff.Comments).AuthorEmail);
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("archived")]
    public async Task comments_of_a_post_that_is_not_public_are_hidden_from_guests(string status)
    {
        var post = await AddPostWithCommentAsync(status);

        var guest = await Client.ListCommentsAsync(new CommentParams { PostId = post });

        Assert.Equal(404, guest.Result?.StatusCode);
        Assert.Empty(guest.Comments);
    }

    private async Task<long> AddPostWithCommentAsync(string status)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var now = DateTime.UtcNow.AddMinutes(-1);
        var post = new PostEntity
        {
            AuthorId = TestAccessToken.UserId, Title = "Access", Slug = $"access-{Guid.NewGuid():N}", Content = "Body", Status = status,
            PublishedAt = status == "draft" ? null : now, CreatedAt = now, UpdatedAt = now
        };
        db.Posts.Add(post);
        await db.SaveChangesAsync();
        db.Comments.Add(new CommentEntity
        {
            PostId = post.Id, UserId = 9, AuthorName = "Reader", AuthorEmail = "reader@example.test",
            Content = "Hello", Status = "approved", CreatedAt = now, UpdatedAt = now
        });
        await db.SaveChangesAsync();
        return post.Id;
    }
}
