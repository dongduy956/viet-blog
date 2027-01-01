using Contracts.Configurations;
using Contracts.Protos.Imports;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("post_api")]
public sealed class post_import_destination_test(host_post host)
{
    [Fact]
    public async Task Category_parent_can_be_declared_later_in_the_same_batch()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var parentSlug = $"parent-{suffix}";
        var childSlug = $"child-{suffix}";
        var request = new CategoryImportBatch { Context = Context() };
        request.Rows.Add(new CategoryImportRow
        {
            RowNumber = 2,
            Name = $"Child {suffix}",
            Slug = childSlug,
            ParentSlug = parentSlug
        });
        request.Rows.Add(new CategoryImportRow
        {
            RowNumber = 3,
            Name = $"Parent {suffix}",
            Slug = parentSlug
        });

        var result = await Client().ImportCategoriesAsync(request, Headers());

        Assert.True(result.Result.Success);
        Assert.Equal(2, result.Created);
        Assert.Equal(0, result.Failed);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var child = await scope.ServiceProvider.GetRequiredService<PostDbContext>()
            .Categories.Include(category => category.Parent)
            .SingleAsync(category => category.Slug == childSlug);
        Assert.Equal(parentSlug, child.Parent!.Slug);
    }

    [Fact]
    public async Task Post_batch_resolves_relations_once_and_persists_all_rows()
    {
        var suffix = Guid.NewGuid().ToString("N");
        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
            var now = DateTime.UtcNow;
            db.Categories.Add(new CategoryEntity
            {
                Name = $"Category {suffix}",
                Slug = $"category-{suffix}",
                CreatedAt = now,
                UpdatedAt = now
            });
            db.Tags.Add(new TagEntity
            {
                Name = $"Tag {suffix}",
                Slug = $"tag-{suffix}",
                CreatedAt = now,
                UpdatedAt = now
            });
            db.Series.Add(new SeriesEntity
            {
                Title = $"Series {suffix}",
                Slug = $"series-{suffix}",
                CreatedAt = now,
                UpdatedAt = now
            });
            await db.SaveChangesAsync();
        }

        var request = new PostImportBatch { Context = Context(), MayChangeStatus = true };
        for (var index = 0; index < 2; index++)
        {
            var row = new PostImportRow
            {
                RowNumber = index + 2,
                AuthorId = 42,
                CategorySlug = $"category-{suffix}",
                Title = $"Post {index} {suffix}",
                Slug = $"post-{index}-{suffix}",
                Content = "Imported content",
                Status = "published"
            };
            row.TagSlugs.Add($"tag-{suffix}");
            row.SeriesSlugs.Add($"series-{suffix}");
            request.Rows.Add(row);
        }

        var result = await Client().ImportPostsAsync(request, Headers());

        Assert.True(result.Result.Success);
        Assert.Equal(2, result.Created);
        Assert.Equal(0, result.Failed);
        await using var verifyScope = host.Host.Services.CreateAsyncScope();
        var posts = await verifyScope.ServiceProvider.GetRequiredService<PostDbContext>()
            .Posts.Include(post => post.Tags).Include(post => post.Series)
            .Where(post => post.Slug.EndsWith(suffix))
            .ToListAsync();
        Assert.Equal(2, posts.Count);
        Assert.All(posts, post =>
        {
            Assert.Single(post.Tags);
            Assert.Single(post.Series);
            Assert.NotNull(post.PublishedAt);
        });
    }

    [Theory]
    [InlineData(null, "published", false, false)]
    [InlineData(null, "", false, true)]
    [InlineData("draft", "published", false, false)]
    [InlineData("published", "draft", false, false)]
    [InlineData("published", "", false, true)]
    [InlineData("published", "Published", false, true)]
    [InlineData("draft", "published", true, true)]
    public async Task import_changes_the_status_only_for_a_requester_who_may_publish(
        string? current, string status, bool mayChangeStatus, bool accepted)
    {
        var slug = $"status-{Guid.NewGuid():N}";
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        if (current != null)
        {
            var now = DateTime.UtcNow;
            db.Posts.Add(new PostEntity
            {
                AuthorId = 42, Title = "Before", Slug = slug, Content = "Body", Status = current,
                PublishedAt = current == "published" ? now : null, CreatedAt = now, UpdatedAt = now
            });
            await db.SaveChangesAsync();
        }

        var result = await Client().ImportPostsAsync(new PostImportBatch
        {
            Context = Context(),
            MayChangeStatus = mayChangeStatus,
            Rows = { new PostImportRow { RowNumber = 2, AuthorId = 42, Title = "After", Slug = slug, Content = "Body", Status = status } }
        }, Headers());

        Assert.Equal(accepted ? [] : ["publish_permission_required"], result.Errors.Select(error => error.Code));
        db.ChangeTracker.Clear();
        var saved = await db.Posts.SingleOrDefaultAsync(post => post.Slug == slug);
        Assert.Equal(accepted ? "After" : current == null ? null : "Before", saved?.Title);
    }

    private PostImportGrpcService.PostImportGrpcServiceClient Client()
    {
        var channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
        {
            HttpHandler = host.Host.Server.CreateHandler()
        });
        return new PostImportGrpcService.PostImportGrpcServiceClient(channel);
    }

    private static ImportBatchContext Context() => new()
    {
        JobId = Random.Shared.NextInt64(1, long.MaxValue),
        BatchIndex = 0,
        Mode = "continue",
        RequestedBy = 42
    };

    private static Metadata Headers() =>
        new() { { ExportSourceOptions.KeyHeader, TestSecurityConfiguration.ExportServiceKey } };
}
