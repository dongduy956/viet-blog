using Contracts.Common;
using Contracts.Protos.Imports;
using Contracts.Protos.Post;
using Google.Protobuf.WellKnownTypes;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Post.Application.Interfaces;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks;

namespace Tests;

/// <summary>Ownership, scheduling, history, trash and old addresses of posts.</summary>
[Collection("post_api")]
public sealed class post_editorial_test(host_post host)
{
    private const string OwnPostsOnly = "post_of_another_author";
    private const string Editor = "posts:31";

    private PostGrpcService.PostGrpcServiceClient Client => new(GrpcChannel.ForAddress(
        "http://localhost", new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() }));

    [Theory]
    [InlineData("posts:15", TestAccessToken.UserId, null)]
    [InlineData("posts:15", 7, OwnPostsOnly)]
    [InlineData(Editor, 7, null)]
    [InlineData(TestAccessToken.FullAccess, 7, null)]
    public async Task only_publishers_change_posts_of_others(string permissions, long author, string? expectedError)
    {
        var headers = TestAccessToken.Headers(permissions);
        var post = await AddPostAsync(author);

        var updated = await Client.UpdatePostAsync(new PostUpdate { Id = post.Id, Title = "Changed" }, headers);
        var batch = await Client.DeletePostsAsync(new BatchDeletion { Ids = { post.Id } }, headers);
        var restored = await Client.RestorePostAsync(new PostLookup { Id = post.Id }, headers);
        var deleted = await Client.DeletePostAsync(new PostLookup { Id = post.Id }, headers);

        Assert.Equal(expectedError, updated.Result?.Errors.Single().Code);
        Assert.Equal(expectedError, batch.Result?.Errors.Single().Code);
        Assert.Equal(expectedError, deleted.Result?.Errors.Single().Code);
        if (expectedError == null) Assert.Null(restored.Result);
        else Assert.NotNull(restored.Result);
        Assert.Equal(expectedError == null ? "Changed" : "Original", (await ReadAsync(post.Id)).Title);
    }

    [Fact]
    public async Task import_follows_the_same_ownership_rule()
    {
        var post = await AddPostAsync(7);
        await using var scope = host.Host.Services.CreateAsyncScope();

        var result = await scope.ServiceProvider.GetRequiredService<IPostService>().ImportAsync(new PostImportBatch
        {
            Context = new ImportBatchContext { JobId = Random.Shared.NextInt64(1, long.MaxValue), Mode = "continue", RequestedBy = TestAccessToken.UserId },
            Rows = { new PostImportRow { RowNumber = 2, AuthorId = TestAccessToken.UserId, Title = "Taken", Slug = post.Slug, Content = "Body" } }
        });

        Assert.Equal(OwnPostsOnly, Assert.Single(result.Errors).Code);
        Assert.Equal("Original", (await ReadAsync(post.Id)).Title);
    }

    [Fact]
    public async Task scheduled_post_is_hidden_until_its_time_and_can_be_published_earlier()
    {
        var headers = TestAccessToken.Headers(Editor);
        var later = DateTime.UtcNow.AddDays(2);
        var created = (await Client.CreatePostAsync(new PostCreation
        {
            Title = "Later", Slug = Slug(), Content = "Body", Status = "published", PublishAt = Timestamp.FromDateTime(later)
        }, headers)).Post;
        await IndexAsync(created.Id);

        Assert.Equal(later, (await ReadAsync(created.Id)).PublishedAt!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal(404, (await Client.GetPublicPostAsync(new PostLookup { Slug = created.Slug })).Result?.StatusCode);

        // Saving the text does not change the schedule.
        await Client.UpdatePostAsync(new PostUpdate { Id = created.Id, Title = "Still later", Status = "published" }, headers);
        Assert.Equal(later, (await ReadAsync(created.Id)).PublishedAt!.Value, TimeSpan.FromSeconds(1));

        await Client.UpdatePostAsync(new PostUpdate
        {
            Id = created.Id, Status = "published", PublishAt = Timestamp.FromDateTime(DateTime.UtcNow.AddMinutes(-1))
        }, headers);
        await IndexAsync(created.Id);
        Assert.Equal("Still later", (await Client.GetPublicPostAsync(new PostLookup { Slug = created.Slug })).Post.Title);
    }

    [Fact]
    public async Task time_of_a_public_post_does_not_move_when_it_is_saved_again()
    {
        var post = await AddPostAsync(TestAccessToken.UserId);

        await Client.UpdatePostAsync(new PostUpdate
        {
            Id = post.Id, Status = "published", PublishAt = Timestamp.FromDateTime(DateTime.UtcNow)
        }, TestAccessToken.Headers(Editor));

        Assert.Equal(post.PublishedAt!.Value, (await ReadAsync(post.Id)).PublishedAt!.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task scheduling_needs_the_publish_permission()
    {
        var post = await AddPostAsync(TestAccessToken.UserId);

        var updated = await Client.UpdatePostAsync(new PostUpdate
        {
            Id = post.Id, PublishAt = Timestamp.FromDateTime(DateTime.UtcNow.AddDays(1))
        }, TestAccessToken.Headers("posts:4"));

        Assert.Equal("publish_permission_required", updated.Result?.Errors.Single().Code);
    }

    [Fact]
    public async Task cover_and_search_texts_are_kept_until_they_are_cleared()
    {
        var headers = TestAccessToken.Headers(Editor);
        var created = (await Client.CreatePostAsync(new PostCreation
        {
            Title = "Cover", Slug = Slug(), Content = "Body", CoverMediaId = 12, SeoTitle = " Search title ", SeoDescription = "Search text"
        }, headers)).Post;
        Assert.Equal((12L, "Search title", "Search text"), (created.CoverMediaId, created.SeoTitle, created.SeoDescription));

        var kept = (await Client.UpdatePostAsync(new PostUpdate { Id = created.Id, Title = "Cover 2" }, headers)).Post;
        Assert.Equal((12L, "Search title", "Search text"), (kept.CoverMediaId, kept.SeoTitle, kept.SeoDescription));

        var cleared = (await Client.UpdatePostAsync(new PostUpdate
        {
            Id = created.Id, CoverMediaId = 0, SeoTitle = "", SeoDescription = ""
        }, headers)).Post;
        Assert.Equal((0L, "", ""), (cleared.CoverMediaId, cleared.SeoTitle, cleared.SeoDescription));

        var tooLong = await Client.UpdatePostAsync(new PostUpdate { Id = created.Id, SeoDescription = new string('a', 501) }, headers);
        Assert.Equal("seo_description_too_long", tooLong.Result?.Errors.Single().Code);
    }

    [Fact]
    public async Task each_saved_text_can_be_read_again()
    {
        var headers = TestAccessToken.Headers(Editor);
        // A post from before the history existed.
        var post = await AddPostAsync(7);
        await Client.UpdatePostAsync(new PostUpdate { Id = post.Id, Content = "Second" }, headers);
        await Client.UpdatePostAsync(new PostUpdate { Id = post.Id, IsFeatured = true }, headers);
        await Client.UpdatePostAsync(new PostUpdate { Id = post.Id, Content = "Third" }, headers);

        var revisions = (await Client.ListPostRevisionsAsync(new PostLookup { Id = post.Id }, headers)).Revisions;

        Assert.Equal([3, 2, 1], revisions.Select(revision => revision.RevisionNumber));
        Assert.Equal([TestAccessToken.UserId, TestAccessToken.UserId, 7], revisions.Select(revision => revision.EditorId));
        var contents = new List<string>();
        foreach (var revision in revisions)
            contents.Add((await Client.GetPostRevisionAsync(
                new PostRevisionLookup { PostId = post.Id, Id = revision.Id }, headers)).Revision.Content);
        Assert.Equal(["Third", "Second", "Body"], contents);
        Assert.Equal(404, (await Client.GetPostRevisionAsync(
            new PostRevisionLookup { PostId = post.Id + 1, Id = revisions[0].Id }, headers)).Result?.StatusCode);
    }

    [Fact]
    public async Task history_keeps_the_latest_fifty_versions()
    {
        var headers = TestAccessToken.Headers(Editor);
        var post = await AddPostAsync(7);
        for (var index = 0; index < 52; index++)
            Assert.Null((await Client.UpdatePostAsync(new PostUpdate { Id = post.Id, Content = $"Text {index}" }, headers)).Result);

        var revisions = (await Client.ListPostRevisionsAsync(new PostLookup { Id = post.Id }, headers)).Revisions;

        Assert.Equal((50, 53, 4), (revisions.Count, revisions[0].RevisionNumber, revisions[^1].RevisionNumber));
    }

    [Fact]
    public async Task deleted_post_comes_back_as_a_draft()
    {
        var headers = TestAccessToken.Headers(Editor);
        var post = await AddPostAsync(7);
        await Client.DeletePostAsync(new PostLookup { Id = post.Id }, headers);

        var deleted = await Client.ListDeletedPostsAsync(new DeletedPostsQuery { Search = post.Slug }, headers);
        var restored = await Client.RestorePostAsync(new PostLookup { Id = post.Id }, headers);

        Assert.NotEmpty(Assert.Single(deleted.Posts).DeletedAt);
        Assert.Equal(("draft", ""), (restored.Post.Status, restored.Post.PublishedAt));
        Assert.Empty((await Client.ListDeletedPostsAsync(new DeletedPostsQuery { Search = post.Slug }, headers)).Posts);
        Assert.Equal(404, (await Client.RestorePostAsync(new PostLookup { Id = post.Id }, headers)).Result?.StatusCode);
    }

    [Fact]
    public async Task old_address_leads_to_the_post_until_another_post_takes_it()
    {
        var headers = TestAccessToken.Headers(Editor);
        var post = await AddPostAsync(7);
        var moved = Slug();
        await Client.UpdatePostAsync(new PostUpdate { Id = post.Id, Slug = moved }, headers);
        await IndexAsync(post.Id);

        Assert.Equal(moved, (await Client.GetPublicPostAsync(new PostLookup { Slug = post.Slug })).Post.Slug);

        // Back and forth must not fail on an address that is already known.
        Assert.Null((await Client.UpdatePostAsync(new PostUpdate { Id = post.Id, Slug = post.Slug }, headers)).Result);
        Assert.Null((await Client.UpdatePostAsync(new PostUpdate { Id = post.Id, Slug = moved }, headers)).Result);

        var successor = (await Client.CreatePostAsync(new PostCreation
        {
            Title = "Successor", Slug = post.Slug, Content = "Body", Status = "published"
        }, headers)).Post;
        await IndexAsync(successor.Id);
        Assert.Equal("Successor", (await Client.GetPublicPostAsync(new PostLookup { Slug = post.Slug })).Post.Title);
    }

    [Fact]
    public async Task series_is_found_by_its_address_with_the_number_of_public_posts()
    {
        var slug = Slug();
        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
            db.Series.Add(new SeriesEntity
            {
                Title = "Series", Slug = slug, IsActive = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
                Posts = { NewPost(7), NewPost(7, "draft") }
            });
            await db.SaveChangesAsync();
        }
        var client = new SeriesGrpcService.SeriesGrpcServiceClient(GrpcChannel.ForAddress(
            "http://localhost", new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() }));

        var found = await client.GetSeriesAsync(new SeriesLookup { Slug = slug });

        Assert.Equal(("Series", 1L), (found.Series.Title, found.Series.PostCount));
        Assert.Equal(404, (await client.GetSeriesAsync(new SeriesLookup { Slug = Slug() })).Result?.StatusCode);
    }

    private static string Slug() => $"editorial-{Guid.NewGuid():N}";

    private static PostEntity NewPost(long author, string status = "published")
    {
        var now = DateTime.UtcNow.AddHours(-1);
        return new PostEntity
        {
            AuthorId = author, Title = "Original", Slug = Slug(), Content = "Body", Status = status,
            PublishedAt = status == "published" ? now : null, CreatedAt = now, UpdatedAt = now
        };
    }

    private async Task<PostEntity> AddPostAsync(long author)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var post = NewPost(author);
        db.Posts.Add(post);
        await db.SaveChangesAsync();
        return post;
    }

    private async Task<PostEntity> ReadAsync(long id)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PostDbContext>().Posts.IgnoreQueryFilters()
            .AsNoTracking().SingleAsync(post => post.Id == id);
    }

    private async Task IndexAsync(long id)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var search = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
        await search.IndexToElsAsync(await search.GetAggregateDataAsync(new PostCdcEvent { PostId = id }));
        await search.RefreshAsync();
    }
}
