using Microsoft.EntityFrameworkCore;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Persistence;

public sealed class ReportingDbContext(DbContextOptions<ReportingDbContext> options) : DbContext(options)
{
    public DbSet<ReportUserEntity> Users => Set<ReportUserEntity>();
    public DbSet<ReportRoleEntity> Roles => Set<ReportRoleEntity>();
    public DbSet<ReportPostEntity> Posts => Set<ReportPostEntity>();
    public DbSet<ReportCommentEntity> Comments => Set<ReportCommentEntity>();
    public DbSet<ReportPostViewEntity> PostViews => Set<ReportPostViewEntity>();
    public DbSet<ReportCategoryEntity> Categories => Set<ReportCategoryEntity>();
    public DbSet<ReportTagEntity> Tags => Set<ReportTagEntity>();
    public DbSet<ReportShortLinkClickEntity> ShortLinkClicks => Set<ReportShortLinkClickEntity>();
    public DbSet<ReportShortLinkEntity> ShortLinks => Set<ReportShortLinkEntity>();
    public DbSet<ReportSeriesEntity> Series => Set<ReportSeriesEntity>();
    public DbSet<ReportMediaFileEntity> MediaFiles => Set<ReportMediaFileEntity>();
    public DbSet<ReportNewsletterSubscriptionEntity> NewsletterSubscriptions => Set<ReportNewsletterSubscriptionEntity>();
    public DbSet<ReportTelegramSubscriptionEntity> TelegramSubscriptions => Set<ReportTelegramSubscriptionEntity>();
    public DbSet<ReportBroadcastJobEntity> BroadcastJobs => Set<ReportBroadcastJobEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureProjection(modelBuilder.Entity<ReportUserEntity>(), "report_users");
        modelBuilder.Entity<ReportUserEntity>(entity =>
        {
            entity.Property(e => e.Email).HasColumnName("email").HasMaxLength(320);
            entity.Property(e => e.Username).HasColumnName("username").HasMaxLength(100);
            entity.Property(e => e.DisplayName).HasColumnName("display_name").HasMaxLength(150);
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.IsEmailConfirmed).HasColumnName("is_email_confirmed");
            entity.Property(e => e.LastLoginAt).HasColumnName("last_login_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.Property(e => e.RoleIdsJson).HasColumnName("role_ids").HasColumnType("jsonb");
            entity.Property(e => e.RoleCodesJson).HasColumnName("role_codes").HasColumnType("jsonb");
            entity.Property(e => e.RoleNamesJson).HasColumnName("role_names").HasColumnType("jsonb");
            entity.HasIndex(e => new { e.IsActive, e.CreatedAt }).HasDatabaseName("idx_report_users_active_created");
            entity.HasIndex(e => new { e.IsEmailConfirmed, e.CreatedAt }).HasDatabaseName("idx_report_users_confirmed_created");
            entity.HasIndex(e => e.LastLoginAt).HasDatabaseName("idx_report_users_last_login");
        });

        ConfigureProjection(modelBuilder.Entity<ReportRoleEntity>(), "report_roles");
        modelBuilder.Entity<ReportRoleEntity>(entity =>
        {
            entity.Property(e => e.Code).HasColumnName("code").HasMaxLength(100);
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(150);
            entity.Property(e => e.IsSystem).HasColumnName("is_system");
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.GrantAllPermissions).HasColumnName("grant_all_permissions");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.HasIndex(e => e.Code).HasDatabaseName("idx_report_roles_code");
            entity.HasIndex(e => new { e.IsActive, e.IsSystem, e.GrantAllPermissions }).HasDatabaseName("idx_report_roles_dashboard");
        });

        ConfigureProjection(modelBuilder.Entity<ReportPostEntity>(), "report_posts");
        modelBuilder.Entity<ReportPostEntity>(entity =>
        {
            entity.Property(e => e.AuthorId).HasColumnName("author_id");
            entity.Property(e => e.CategoryId).HasColumnName("category_id");
            entity.Property(e => e.CategoryName).HasColumnName("category_name").HasMaxLength(150);
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(255);
            entity.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(280);
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(50);
            entity.Property(e => e.ViewCount).HasColumnName("view_count");
            entity.Property(e => e.SaveCount).HasColumnName("save_count");
            entity.Property(e => e.ViewerCount).HasColumnName("viewer_count");
            entity.Property(e => e.ReadingTimeMinutes).HasColumnName("reading_time_minutes");
            entity.Property(e => e.IsFeatured).HasColumnName("is_featured");
            entity.Property(e => e.PublishedAt).HasColumnName("published_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.Property(e => e.CategoryIdsJson).HasColumnName("category_ids").HasColumnType("jsonb");
            entity.Property(e => e.CategorySlugsJson).HasColumnName("category_slugs").HasColumnType("jsonb");
            entity.Property(e => e.TagIdsJson).HasColumnName("tag_ids").HasColumnType("jsonb");
            entity.Property(e => e.AllTagIdsJson).HasColumnName("all_tag_ids").HasColumnType("jsonb");
            entity.Property(e => e.TagNamesJson).HasColumnName("tag_names").HasColumnType("jsonb");
            entity.Property(e => e.TagSlugsJson).HasColumnName("tag_slugs").HasColumnType("jsonb");
            entity.Property(e => e.SeriesIdsJson).HasColumnName("series_ids").HasColumnType("jsonb");
            entity.Property(e => e.AllSeriesIdsJson).HasColumnName("all_series_ids").HasColumnType("jsonb");
            entity.Property(e => e.SeriesTitlesJson).HasColumnName("series_titles").HasColumnType("jsonb");
            entity.Property(e => e.SavedByJson).HasColumnName("saved_by").HasColumnType("jsonb");
            entity.Property(e => e.ViewedByJson).HasColumnName("viewed_by").HasColumnType("jsonb");
            entity.HasIndex(e => new { e.Status, e.CreatedAt }).HasDatabaseName("idx_report_posts_status_created");
            entity.HasIndex(e => new { e.IsFeatured, e.CreatedAt }).HasDatabaseName("idx_report_posts_featured_created");
            entity.HasIndex(e => e.PublishedAt).HasDatabaseName("idx_report_posts_published");
        });

        ConfigureProjection(modelBuilder.Entity<ReportCommentEntity>(), "report_comments");
        modelBuilder.Entity<ReportCommentEntity>(entity =>
        {
            entity.Property(e => e.PostId).HasColumnName("post_id");
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(50);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.HasIndex(e => new { e.Status, e.CreatedAt }).HasDatabaseName("idx_report_comments_status_created");
            entity.HasIndex(e => new { e.PostId, e.CreatedAt }).HasDatabaseName("idx_report_comments_post_created");
        });

        ConfigureProjection(modelBuilder.Entity<ReportPostViewEntity>(), "report_post_views");
        modelBuilder.Entity<ReportPostViewEntity>(entity =>
        {
            entity.Property(e => e.PostId).HasColumnName("post_id");
            entity.Property(e => e.ViewedAt).HasColumnName("viewed_at");
            entity.HasIndex(e => e.ViewedAt).HasDatabaseName("idx_report_post_views_viewed_at");
            entity.HasIndex(e => new { e.PostId, e.ViewedAt }).HasDatabaseName("idx_report_post_views_post_viewed_at");
        });

        ConfigureProjection(modelBuilder.Entity<ReportCategoryEntity>(), "report_categories");
        modelBuilder.Entity<ReportCategoryEntity>(entity =>
        {
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(150);
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.HasIndex(e => new { e.IsActive, e.Name }).HasDatabaseName("idx_report_categories_active_name");
        });

        ConfigureProjection(modelBuilder.Entity<ReportShortLinkEntity>(), "report_short_links");
        modelBuilder.Entity<ReportShortLinkEntity>(entity =>
        {
            entity.Property(e => e.Code).HasColumnName("code");
            entity.Property(e => e.TargetType).HasColumnName("target_type");
            entity.Property(e => e.IsShared).HasColumnName("is_shared");
            entity.Property(e => e.HasPassword).HasColumnName("has_password");
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.UtmCampaign).HasColumnName("utm_campaign");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasIndex(e => e.CreatedAt).HasDatabaseName("idx_report_short_links_time");
        });

        ConfigureProjection(modelBuilder.Entity<ReportShortLinkClickEntity>(), "report_short_link_clicks");
        modelBuilder.Entity<ReportShortLinkClickEntity>(entity =>
        {
            entity.Property(e => e.LinkId).HasColumnName("link_id");
            entity.Property(e => e.DayStartUtc).HasColumnName("day_start_utc");
            entity.Property(e => e.Source).HasColumnName("source");
            entity.Property(e => e.Device).HasColumnName("device");
            entity.Property(e => e.Clicks).HasColumnName("clicks");
            entity.HasIndex(e => new { e.DayStartUtc, e.LinkId }).HasDatabaseName("idx_report_short_link_clicks_time");
        });

        ConfigureProjection(modelBuilder.Entity<ReportTagEntity>(), "report_tags");
        modelBuilder.Entity<ReportTagEntity>(entity =>
        {
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(150);
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.HasIndex(e => new { e.IsActive, e.Name }).HasDatabaseName("idx_report_tags_active_name");
        });

        ConfigureProjection(modelBuilder.Entity<ReportSeriesEntity>(), "report_series");
        modelBuilder.Entity<ReportSeriesEntity>(entity =>
        {
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(255);
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.HasIndex(e => new { e.IsActive, e.Title }).HasDatabaseName("idx_report_series_active_title");
        });

        ConfigureProjection(modelBuilder.Entity<ReportMediaFileEntity>(), "report_media_files");
        modelBuilder.Entity<ReportMediaFileEntity>(entity =>
        {
            entity.Property(e => e.MimeType).HasColumnName("mime_type").HasMaxLength(255);
            entity.Property(e => e.FileSize).HasColumnName("file_size");
            entity.Property(e => e.AltText).HasColumnName("alt_text");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.HasIndex(e => new { e.MimeType, e.CreatedAt }).HasDatabaseName("idx_report_media_mime_created");
            entity.HasIndex(e => e.CreatedAt).HasDatabaseName("idx_report_media_created");
        });

        ConfigureProjection(modelBuilder.Entity<ReportNewsletterSubscriptionEntity>(), "report_newsletter_subscriptions");
        modelBuilder.Entity<ReportNewsletterSubscriptionEntity>(entity =>
        {
            entity.Property(e => e.Email).HasColumnName("email").HasMaxLength(320);
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.SubscribedAt).HasColumnName("subscribed_at");
            entity.Property(e => e.UnsubscribedAt).HasColumnName("unsubscribed_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.HasIndex(e => new { e.IsActive, e.SubscribedAt }).HasDatabaseName("idx_report_newsletter_active_subscribed");
        });

        ConfigureProjection(modelBuilder.Entity<ReportTelegramSubscriptionEntity>(), "report_telegram_subscriptions");
        modelBuilder.Entity<ReportTelegramSubscriptionEntity>(entity =>
        {
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TelegramUserId).HasColumnName("telegram_user_id");
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.SubscribedAt).HasColumnName("subscribed_at");
            entity.Property(e => e.UnsubscribedAt).HasColumnName("unsubscribed_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.HasIndex(e => new { e.IsActive, e.SubscribedAt }).HasDatabaseName("idx_report_telegram_active_subscribed");
            entity.HasIndex(e => e.UserId).HasDatabaseName("idx_report_telegram_user");
        });

        ConfigureProjection(modelBuilder.Entity<ReportBroadcastJobEntity>(), "report_broadcast_jobs");
        modelBuilder.Entity<ReportBroadcastJobEntity>(entity =>
        {
            entity.Property(e => e.RequestedBy).HasColumnName("requested_by");
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(50);
            entity.Property(e => e.Progress).HasColumnName("progress");
            entity.Property(e => e.Attempts).HasColumnName("attempts");
            entity.Property(e => e.IsScheduled).HasColumnName("is_scheduled");
            entity.Property(e => e.ScheduledAt).HasColumnName("scheduled_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.EntityUpdatedAt).HasColumnName("entity_updated_at");
            entity.Property(e => e.StartedAt).HasColumnName("started_at");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.Property(e => e.Channel).HasColumnName("channel").HasMaxLength(50);
            entity.Property(e => e.Subject).HasColumnName("subject").HasMaxLength(500);
            entity.Property(e => e.RecipientCount).HasColumnName("recipient_count");
            entity.Property(e => e.Succeeded).HasColumnName("succeeded");
            entity.Property(e => e.Failed).HasColumnName("failed");
            entity.HasIndex(e => new { e.Status, e.CreatedAt }).HasDatabaseName("idx_report_broadcast_status_created");
            entity.HasIndex(e => new { e.Channel, e.CreatedAt }).HasDatabaseName("idx_report_broadcast_channel_created");
            entity.HasIndex(e => e.ScheduledAt).HasDatabaseName("idx_report_broadcast_scheduled");
        });

    }

    private static void ConfigureProjection<TEntity>(
        Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TEntity> entity,
        string tableName)
        where TEntity : class, IReportEntity
    {
        entity.ToTable(tableName);
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
    }
}
