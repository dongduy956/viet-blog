using Auth.Domain.Entities;
using Auth.Infrastructure.Persistence;
using Media.Domain.Entities;
using Media.Infrastructure.Persistence;
using Notification.Domain.Entities;
using Notification.Infrastructure.Persistence;
using Post.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Tests;

public sealed class SqlIndexModelTests
{
    [Fact]
    public void Auth_indexes_match_sql()
    {
        using var context = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>()
            .UseNpgsql("Host=localhost;Database=index_model").Options);
        var model = context.GetService<IDesignTimeModel>().Model;

        AssertIndexes(model,
            "idx_users_admin_cursor", "idx_roles_admin_cursor",
            "idx_refresh_tokens_expires_at", "idx_refresh_tokens_session_cursor",
            "idx_modules_sort_not_deleted", "idx_actions_sort_not_deleted",
            "idx_user_follows_to_notify", "idx_user_follows_followers", "idx_user_follows_following", "idx_external_logins_user",
            "idx_audit_logs_admin_cursor", "idx_audit_logs_actor_cursor", "idx_audit_logs_entity_cursor");
        AssertIndex(model.FindEntityType(typeof(RoleEntity))!, "idx_roles_admin_cursor",
            [nameof(RoleEntity.CreatedAt), nameof(RoleEntity.Id)], "deleted_at IS NULL", [true, true]);
        AssertUnique(model.FindEntityType(typeof(UserEntity))!, nameof(UserEntity.Email));
        AssertUnique(model.FindEntityType(typeof(RoleEntity))!, nameof(RoleEntity.Name));
        AssertUnique(model.FindEntityType(typeof(ActionEntity))!, nameof(ActionEntity.Code));
    }

    [Fact]
    public void Post_indexes_match_sql()
    {
        using var context = new PostDbContext(new DbContextOptionsBuilder<PostDbContext>()
            .UseNpgsql("Host=localhost;Database=index_model").Options);
        var model = context.GetService<IDesignTimeModel>().Model;

        AssertIndexes(model,
            "idx_posts_public_cursor", "idx_posts_public_category_cursor", "idx_posts_admin_cursor",
            "idx_posts_author_cursor", "idx_post_tags_tag_post",
            "idx_categories_sort_not_deleted", "idx_categories_parent_sort_not_deleted",
            "idx_tags_name_not_deleted", "idx_tags_admin_cursor",
            "idx_comments_public_post", "idx_comments_admin_cursor", "idx_comments_status_cursor",
            "idx_comments_parent_public", "idx_series_admin_cursor",
            "idx_post_series_series_sort", "idx_post_series_post_series",
            "idx_saved_posts_user_cursor", "idx_post_views_user_history", "idx_post_views_viewed_at",
            "idx_short_links_admin_cursor", "idx_short_links_clicks_cursor",
            "idx_posts_to_notify", "idx_posts_deleted", "idx_comments_to_notify",
            "idx_comment_likes_to_notify", "idx_comment_likes_user", "idx_comment_reports_user");
        AssertIndex(model.FindEntityType(typeof(Post.Domain.Entities.PostEntity))!,
            "idx_posts_public_cursor", ["PublishedAt", "Id"],
            "status = 'published' AND deleted_at IS NULL", [true, true]);
        Assert.Equal(["Id"], model.FindEntityType(typeof(Post.Domain.Entities.PostEntity))!
            .FindPrimaryKey()!.Properties.Select(property => property.Name));
        AssertIndex(model.FindEntityType(typeof(Post.Domain.Entities.PostEntity))!,
            "idx_posts_public_category_cursor", ["CategoryId", "PublishedAt", "Id"],
            "status = 'published' AND deleted_at IS NULL", [false, true, true]);
        foreach (var entity in new[] { "PostEntity", "CategoryEntity", "TagEntity", "SeriesEntity" })
            AssertUnique(model.GetEntityTypes().Single(type => type.ClrType.Name == entity), "Slug");
        var links = model.FindEntityType(typeof(Post.Domain.Entities.ShortLinkEntity))!;
        AssertUnique(links, "Code");
        AssertIndex(links, "ux_short_links_shared_target", ["TargetType", "TargetId"],
            "is_shared AND deleted_at IS NULL", null);
        var join = model.FindEntityType("post_series")!;
        Assert.Equal(["series_id", "post_id"], join.FindPrimaryKey()!.Properties.Select(property => property.Name));
        AssertIndex(join, "idx_post_series_series_sort", ["series_id", "sort_order", "post_id"],
            null, null);
    }

    [Fact]
    public void Media_indexes_match_sql()
    {
        using var context = new MediaDbContext(new DbContextOptionsBuilder<MediaDbContext>()
            .UseNpgsql("Host=localhost;Database=index_model").Options);
        var model = context.GetService<IDesignTimeModel>().Model;

        AssertIndexes(model, "idx_media_files_admin_cursor", "idx_media_files_uploader_cursor");
        AssertIndex(model.FindEntityType(typeof(MediaFileEntity))!, "idx_media_files_uploader_cursor",
            ["UploaderId", "CreatedAt", "Id"], "deleted_at IS NULL", [false, true, true]);
    }

    [Fact]
    public void Notification_indexes_match_sql()
    {
        using var context = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>()
            .UseNpgsql("Host=localhost;Database=index_model").Options);
        var model = context.GetService<IDesignTimeModel>().Model;

        AssertIndexes(model,
            "idx_telegram_subscriptions_active_cursor",
            "idx_telegram_connect_tokens_user_cursor", "idx_telegram_connect_tokens_available",
            "idx_newsletter_subscriptions_active_cursor",
            "idx_user_notifications_recipient", "idx_user_notifications_unread");
        AssertIndex(model.FindEntityType(typeof(TelegramSubscriptionEntity))!,
            "idx_telegram_subscriptions_active_cursor", ["IsActive", "SubscribedAt", "Id"],
            null, [false, true, true]);
        AssertIndex(model.FindEntityType(typeof(TelegramConnectTokenEntity))!,
            "idx_telegram_connect_tokens_available", ["ExpiresAt", "Id"], "used_at IS NULL", null);
    }

    private static void AssertIndexes(IModel model, params string[] expected)
    {
        var actual = model.GetEntityTypes()
            .SelectMany(entity => entity.GetIndexes())
            .Select(index => index.GetDatabaseName())
            .Where(name => name is not null && name.StartsWith("idx_", StringComparison.Ordinal))
            .OrderBy(name => name)
            .ToArray();

        Assert.Equal(expected.OrderBy(name => name), actual);
    }

    private static void AssertUnique(IEntityType entity, string propertyName) =>
        Assert.Contains(entity.GetIndexes(), index => index.IsUnique &&
            index.Properties.Count == 1 && index.Properties[0].Name == propertyName);

    private static void AssertIndex(
        IEntityType entity,
        string name,
        string[] properties,
        string? filter,
        bool[]? descending)
    {
        var index = Assert.Single(entity.GetIndexes(), index => index.GetDatabaseName() == name);
        Assert.Equal(properties, index.Properties.Select(property => property.Name));
        Assert.Equal(filter, index.GetFilter());
        if (descending is not null)
            Assert.Equal(descending, (index.IsDescending ?? []).Count == 0
                ? Enumerable.Repeat(true, index.Properties.Count)
                : index.IsDescending!);
    }
}
