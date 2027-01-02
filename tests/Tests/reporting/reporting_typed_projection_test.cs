using System.Reflection;
using System.Text.Json;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;
using Reporting.Infrastructure;
using Auth.Infrastructure.Sinks.Avro;
using Jobs.Infrastructure.Sinks.Avro;
using Media.Infrastructure.Sinks.Avro;
using Notification.Infrastructure.Sinks.Avro;
using Post.Infrastructure.Sinks.Avro;
using Reporting.Infrastructure.Persistence;
using Reporting.Infrastructure.Projections;
using Reporting.Infrastructure.Projections.Auth;
using Reporting.Infrastructure.Projections.Jobs;
using Reporting.Infrastructure.Projections.Media;
using Reporting.Infrastructure.Projections.Notification;
using Reporting.Infrastructure.Projections.Post;

namespace Tests;

[Collection("reporting_api")]
public sealed class reporting_typed_projection_test(host_reporting host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task link_click_replay_replaces_counts_and_tombstones_remove_mirrors()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ReportingDbContext>();
        var options = services.GetRequiredService<IOptions<KafkaOption>>();
        var start = new DateOnly(2026, 12, 31);
        var link = new ShortLinkSearch
        {
            Id = 7, Code = "winter", IsActive = true, HasPassword = true, TargetType = "url",
            CreatedAt = DateTime.UtcNow.Ticks, UtmCampaign = "winter"
        };
        await ApplyAsync<ReportShortLinkEntity, ShortLinkSearch>(services, m => new ShortLinkProjectionConsumer(options, m), link, 7);
        var row = new Post.Domain.Entities.ShortLinkClickEntity
        {
            Id = 8, LinkId = 7, Day = start, Source = "google", Device = "desktop"
        };
        foreach (var count in new long[] { 1, 3, 3 })
        {
            row.Clicks = count;
            var value = Post.Infrastructure.Sinks.ShortLinkClickKafka.Project(row);
            await ApplyAsync<ReportShortLinkClickEntity, ShortLinkClick>(services,
                m => new ShortLinkClickProjectionConsumer(options, m), value, row.Id);
        }
        Assert.True((await db.ShortLinks.SingleAsync()).HasPassword);
        var click = await db.ShortLinkClicks.SingleAsync();
        Assert.Equal(3, click.Clicks);
        Assert.Equal(new DateTime(2026, 12, 30, 17, 0, 0, DateTimeKind.Utc), click.DayStartUtc);
        await ApplyAsync<ReportShortLinkEntity, ShortLinkSearch>(services, m => new ShortLinkProjectionConsumer(options, m), null!, 7);
        await ApplyAsync<ReportShortLinkClickEntity, ShortLinkClick>(services,
            m => new ShortLinkClickProjectionConsumer(options, m), null!, row.Id);
        Assert.Empty(await db.ShortLinks.ToListAsync());
        Assert.Empty(await db.ShortLinkClicks.ToListAsync());
    }

    [Fact]
    public async Task auth_user_consumer_maps_roles_and_optional_fields()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;

        await ApplyAsync<ReportUserEntity, UserSearch>(
            scope.ServiceProvider,
            mirror => new AuthUserProjectionSink(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new UserSearch
            {
                Id = 1, Email = "old@example.com", Username = "old", DisplayName = "Old User",
                IsActive = true, IsEmailConfirmed = false, LastLoginAt = null,
                CreatedAt = now, UpdatedAt = now,
                RoleIds = [10], RoleCodes = ["admin"], RoleNames = ["Admin"]
            },
            1);

        var user = await context.Users.SingleAsync();
        Assert.False(user.IsEmailConfirmed);
        Assert.Null(user.LastLoginAt);
        Assert.Equal("[10]", user.RoleIdsJson);
        Assert.Equal("[\"admin\"]", user.RoleCodesJson);
        Assert.Equal("[\"Admin\"]", user.RoleNamesJson);
    }

    [Fact]
    public async Task auth_role_consumer_preserves_permission_flag()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;

        await ApplyAsync<ReportRoleEntity, Role>(
            scope.ServiceProvider,
            mirror => new AuthRoleProjectionSink(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new Role
            {
                Id = 10, Code = "admin", Name = "Admin", IsSystem = true,
                IsActive = true, GrantAllPermissions = false, CreatedAt = now, UpdatedAt = now
            },
            10);

        var role = await context.Roles.SingleAsync();
        Assert.False(role.GrantAllPermissions);
        Assert.True(role.IsSystem);
    }

    [Fact]
    public async Task broadcast_consumer_maps_result_counts_and_null_dates()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;

        await ApplyAsync<ReportBroadcastJobEntity, BroadcastJob>(
            scope.ServiceProvider,
            mirror => new BroadcastJobProjectionConsumer(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new BroadcastJob
            {
                Id = 20, RequestedBy = 1, Status = "completed", Progress = 10,
                Attempts = 1, IsScheduled = false, CreatedAt = now, UpdatedAt = now,
                CompletedAt = now, Channel = "email", Subject = "subject",
                RecipientCount = 10, Succeeded = 0, Failed = 0
            },
            20);

        var job = await context.BroadcastJobs.SingleAsync();
        Assert.Equal(0, job.Succeeded);
        Assert.Equal(0, job.Failed);
        Assert.Null(job.ScheduledAt);
        Assert.Null(job.StartedAt);
        Assert.Equal(ToPostgresTimestamp(now), job.CompletedAt);
    }

    [Fact]
    public async Task post_consumer_falls_back_to_direct_tag_and_series_ids()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;

        await ApplyAsync<ReportPostEntity, PostSearch>(
            scope.ServiceProvider,
            mirror => new PostProjectionConsumer(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new PostSearch
            {
                Id = 30, AuthorId = 1, Title = "Title", Slug = "title", Status = "published",
                CreatedAt = now, UpdatedAt = now, TagIds = [1, 2], SeriesIds = [7],
                AllTagIds = [], AllSeriesIds = [], TagNames = [], SeriesTitles = []
            },
            30);

        var post = await context.Posts.SingleAsync();
        Assert.Equal([1L, 2L], JsonSerializer.Deserialize<long[]>(post.AllTagIdsJson) ?? []);
        Assert.Equal([7L], JsonSerializer.Deserialize<long[]>(post.AllSeriesIdsJson) ?? []);
        Assert.Equal(0, post.SaveCount);
        Assert.Equal(0, post.ViewerCount);
    }

    [Fact]
    public async Task comment_consumer_mirrors_status_and_post_id()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;
        await ApplyAsync<ReportCommentEntity, CommentSearch>(
            scope.ServiceProvider,
            mirror => new CommentProjectionConsumer(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new CommentSearch { Id = 31, PostId = 30, Status = "approved", CreatedAt = now, UpdatedAt = now },
            31);

        var comment = await context.Comments.SingleAsync();
        Assert.Equal(30, comment.PostId);
        Assert.Equal("approved", comment.Status);
    }

    [Fact]
    public async Task post_view_consumer_mirrors_viewed_at_as_utc()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;
        await ApplyAsync<ReportPostViewEntity, PostViewSearch>(
            scope.ServiceProvider,
            mirror => new PostViewProjectionConsumer(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new PostViewSearch { Id = 32, PostId = 30, ViewedAt = now },
            32);

        var view = await context.PostViews.SingleAsync();
        Assert.Equal(30, view.PostId);
        Assert.Equal(ToPostgresTimestamp(now), view.ViewedAt);
    }

    [Fact]
    public async Task category_consumer_mirrors_active_status()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;
        await ApplyAsync<ReportCategoryEntity, CategorySearch>(
            scope.ServiceProvider,
            mirror => new CategoryProjectionConsumer(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new CategorySearch { Id = 33, Name = "Backend", IsActive = false, CreatedAt = now, UpdatedAt = now },
            33);

        var category = await context.Categories.SingleAsync();
        Assert.Equal("Backend", category.Name);
        Assert.False(category.IsActive);
    }

    [Fact]
    public async Task tag_consumer_mirrors_active_status()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;
        await ApplyAsync<ReportTagEntity, TagSearch>(
            scope.ServiceProvider,
            mirror => new TagProjectionConsumer(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new TagSearch { Id = 34, Name = "Kafka", IsActive = true, CreatedAt = now, UpdatedAt = now },
            34);

        var tag = await context.Tags.SingleAsync();
        Assert.Equal("Kafka", tag.Name);
        Assert.True(tag.IsActive);
    }

    [Fact]
    public async Task series_consumer_mirrors_title_and_active_status()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;
        await ApplyAsync<ReportSeriesEntity, SeriesSearch>(
            scope.ServiceProvider,
            mirror => new SeriesProjectionConsumer(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new SeriesSearch { Id = 35, Title = "C# Series", IsActive = true, CreatedAt = now, UpdatedAt = now },
            35);

        var series = await context.Series.SingleAsync();
        Assert.Equal("C# Series", series.Title);
        Assert.True(series.IsActive);
    }

    [Fact]
    public async Task media_consumer_mirrors_size_mime_and_nullable_alt_text()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;
        await ApplyAsync<ReportMediaFileEntity, MediaFileSearch>(
            scope.ServiceProvider,
            mirror => new MediaFileProjectionConsumer(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new MediaFileSearch { Id = 36, MimeType = "image/png", FileSize = 1024, AltText = null!, CreatedAt = now },
            36);

        var media = await context.MediaFiles.SingleAsync();
        Assert.Equal("image/png", media.MimeType);
        Assert.Equal(1024, media.FileSize);
        Assert.Null(media.AltText);
    }

    [Fact]
    public async Task newsletter_consumer_preserves_nullable_unsubscribed_at()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;
        await ApplyAsync<ReportNewsletterSubscriptionEntity, NewsletterSubscription>(
            scope.ServiceProvider,
            mirror => new NewsletterSubscriptionProjectionConsumer(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new NewsletterSubscription
            {
                Id = 37, Email = "reader@example.com", IsActive = true,
                SubscribedAt = now, UnsubscribedAt = null, CreatedAt = now, UpdatedAt = now
            },
            37);

        var newsletter = await context.NewsletterSubscriptions.SingleAsync();
        Assert.True(newsletter.IsActive);
        Assert.Null(newsletter.UnsubscribedAt);
    }

    [Fact]
    public async Task telegram_consumer_preserves_nullable_user_id_and_unsubscribed_at()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow.Ticks;
        await ApplyAsync<ReportTelegramSubscriptionEntity, TelegramSubscription>(
            scope.ServiceProvider,
            mirror => new TelegramSubscriptionProjectionConsumer(scope.ServiceProvider.GetRequiredService<IOptions<KafkaOption>>(), mirror),
            new TelegramSubscription
            {
                Id = 38, UserId = null, TelegramUserId = 123456, IsActive = true,
                SubscribedAt = now, UnsubscribedAt = null, CreatedAt = now, UpdatedAt = now
            },
            38);

        var telegram = await context.TelegramSubscriptions.SingleAsync();
        Assert.Null(telegram.UserId);
        Assert.Equal(123456, telegram.TelegramUserId);
        Assert.Null(telegram.UnsubscribedAt);
    }

    private async Task ApplyAsync<TEntity, TAvro>(
        IServiceProvider serviceProvider,
        Func<ReportingMirrorService<TEntity>, KafkaSink<EntityKey, TAvro>> consumerFactory,
        TAvro value,
        long id)
        where TEntity : class, IReportEntity
        where TAvro : class
    {
        var mirror = serviceProvider.GetRequiredService<ReportingMirrorService<TEntity>>();
        var consumer = consumerFactory(mirror);
        var method = consumer.GetType().GetMethod("ConsumeAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var messages = new[]
        {
            new ConsumeResult<EntityKey, TAvro>
            {
                Message = new Message<EntityKey, TAvro>
                {
                    Key = new EntityKey { Id = id }, Value = value
                }
            }
        };
        await (Task)method.Invoke(consumer, [messages, CancellationToken.None])!;
    }

    private static DateTime ToPostgresTimestamp(long ticks) =>
        new(ticks - ticks % TimeSpan.TicksPerMicrosecond, DateTimeKind.Utc);
}
