using Microsoft.EntityFrameworkCore;
using Contracts.Persistence;
using Post.Domain.Entities;
using PostEntity = Post.Domain.Entities.PostEntity;

namespace Post.Infrastructure.Persistence;

public class PostDbContext : DbContext
{
    public PostDbContext(DbContextOptions<PostDbContext> options) : base(options) { }

    public DbSet<PostEntity> Posts => Set<PostEntity>();
    public DbSet<CategoryEntity> Categories => Set<CategoryEntity>();
    public DbSet<TagEntity> Tags => Set<TagEntity>();
    public DbSet<CommentEntity> Comments => Set<CommentEntity>();
    public DbSet<SeriesEntity> Series => Set<SeriesEntity>();
    public DbSet<SeriesEntity> SeriesEntity => Series;
    public DbSet<SavedPostEntity> SavedPosts => Set<SavedPostEntity>();
    public DbSet<PostViewEntity> PostViews => Set<PostViewEntity>();
    public DbSet<ShortLinkEntity> ShortLinks => Set<ShortLinkEntity>();
    public DbSet<ShortLinkClickEntity> ShortLinkClicks => Set<ShortLinkClickEntity>();
    public DbSet<PostRevisionEntity> PostRevisions => Set<PostRevisionEntity>();
    public DbSet<PostSlugRedirectEntity> PostSlugRedirects => Set<PostSlugRedirectEntity>();
    public DbSet<CommentLikeEntity> CommentLikes => Set<CommentLikeEntity>();
    public DbSet<CommentReportEntity> CommentReports => Set<CommentReportEntity>();
    public DbSet<ImportBatchReceiptEntity> ImportBatchReceipts => Set<ImportBatchReceiptEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PostEntity>(entity =>
        {
            entity.ToTable("posts");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AuthorId).HasColumnName("author_id");
            entity.Property(e => e.CategoryId).HasColumnName("category_id");
            entity.Property(e => e.CoverMediaId).HasColumnName("cover_media_id");
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(255);
            entity.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(280);
            entity.Property(e => e.Summary).HasColumnName("summary");
            entity.Property(e => e.Content).HasColumnName("content");
            entity.Property(e => e.ContentType).HasColumnName("content_type").HasMaxLength(50);
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(50);
            entity.Property(e => e.ReadingTimeMinutes).HasColumnName("reading_time_minutes");
            entity.Property(e => e.ViewCount).HasColumnName("view_count");
            entity.Property(e => e.IsFeatured).HasColumnName("is_featured");
            entity.Property(e => e.SeoTitle).HasColumnName("seo_title").HasMaxLength(255);
            entity.Property(e => e.SeoDescription).HasColumnName("seo_description");
            entity.Property(e => e.SeoKeywords).HasColumnName("seo_keywords");
            entity.Property(e => e.PublishedAt).HasColumnName("published_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.Property(e => e.NotifiedAt).HasColumnName("notified_at");
            entity.HasIndex(e => e.PublishedAt)
                .HasFilter("status = 'published' AND notified_at IS NULL AND deleted_at IS NULL")
                .HasDatabaseName("idx_posts_to_notify");
            entity.HasIndex(e => e.DeletedAt).IsDescending()
                .HasFilter("deleted_at IS NOT NULL").HasDatabaseName("idx_posts_deleted");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            entity.HasIndex(e => e.Slug).IsUnique();
            entity.HasIndex(e => new { e.PublishedAt, e.Id }).IsDescending()
                .HasFilter("status = 'published' AND deleted_at IS NULL")
                .HasDatabaseName("idx_posts_public_cursor");
            entity.HasIndex(e => new { e.CategoryId, e.PublishedAt, e.Id })
                .IsDescending(false, true, true)
                .HasFilter("status = 'published' AND deleted_at IS NULL")
                .HasDatabaseName("idx_posts_public_category_cursor");
            entity.HasIndex(e => new { e.CreatedAt, e.Id }).IsDescending()
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_posts_admin_cursor");
            entity.HasIndex(e => new { e.AuthorId, e.CreatedAt, e.Id })
                .IsDescending(false, true, true)
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_posts_author_cursor");

            entity.HasOne(e => e.Category).WithMany(c => c.Posts).HasForeignKey(e => e.CategoryId);
            entity.HasMany(e => e.Tags).WithMany(t => t.Posts)
                .UsingEntity<Dictionary<string, object>>("post_tags",
                    j => j.HasOne<TagEntity>().WithMany().HasForeignKey("tag_id"),
                    j => j.HasOne<PostEntity>().WithMany().HasForeignKey("post_id"),
                    j => j.HasIndex("tag_id", "post_id").HasDatabaseName("idx_post_tags_tag_post"));
        });

        modelBuilder.Entity<CategoryEntity>(entity =>
        {
            entity.ToTable("categories");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(150);
            entity.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(180);
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.ParentId).HasColumnName("parent_id");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            entity.HasIndex(e => e.Slug).IsUnique();
            entity.HasIndex(e => new { e.SortOrder, e.Id })
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_categories_sort_not_deleted");
            entity.HasIndex(e => new { e.ParentId, e.SortOrder, e.Id })
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_categories_parent_sort_not_deleted");
        });

        modelBuilder.Entity<TagEntity>(entity =>
        {
            entity.ToTable("tags");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(100);
            entity.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(120);
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            entity.HasIndex(e => e.Slug).IsUnique();
            entity.HasIndex(e => new { e.Name, e.Id })
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_tags_name_not_deleted");
            entity.HasIndex(e => new { e.CreatedAt, e.Id }).IsDescending()
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_tags_admin_cursor");
        });

        modelBuilder.Entity<CommentEntity>(entity =>
        {
            entity.ToTable("comments");
            entity.Property(e => e.ReplyToId).HasColumnName("reply_to_id");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.PostId).HasColumnName("post_id");
            entity.Property(e => e.ParentId).HasColumnName("parent_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.AuthorName).HasColumnName("author_name").HasMaxLength(150);
            entity.Property(e => e.AuthorEmail).HasColumnName("author_email").HasMaxLength(254);
            entity.Property(e => e.AuthorWebsite).HasColumnName("author_website");
            entity.Property(e => e.Content).HasColumnName("content");
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(50);
            entity.Property(e => e.IpAddress).HasColumnName("ip_address").HasMaxLength(45);
            entity.Property(e => e.UserAgent).HasColumnName("user_agent");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.Property(e => e.EditedAt).HasColumnName("edited_at");
            entity.Property(e => e.NotifiedAt).HasColumnName("notified_at");
            entity.HasIndex(e => e.CreatedAt)
                .HasFilter("status = 'approved' AND notified_at IS NULL AND deleted_at IS NULL")
                .HasDatabaseName("idx_comments_to_notify");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            entity.HasIndex(e => new { e.PostId, e.CreatedAt, e.Id })
                .HasFilter("status = 'approved' AND deleted_at IS NULL")
                .HasDatabaseName("idx_comments_public_post");
            entity.HasIndex(e => new { e.CreatedAt, e.Id }).IsDescending()
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_comments_admin_cursor");
            entity.HasIndex(e => new { e.Status, e.CreatedAt, e.Id })
                .IsDescending(false, true, true)
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_comments_status_cursor");
            entity.HasIndex(e => new { e.ParentId, e.CreatedAt, e.Id })
                .HasFilter("status = 'approved' AND deleted_at IS NULL")
                .HasDatabaseName("idx_comments_parent_public");
        });

        modelBuilder.Entity<SeriesEntity>(entity =>
        {
            entity.ToTable("series");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(255);
            entity.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(280);
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.CoverMediaId).HasColumnName("cover_media_id");
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            entity.HasIndex(e => e.Slug).IsUnique();
            entity.HasIndex(e => new { e.CreatedAt, e.Id }).IsDescending()
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_series_admin_cursor");

            entity.HasMany(e => e.Posts).WithMany(p => p.Series)
                .UsingEntity<Dictionary<string, object>>("post_series",
                    j => j.HasOne<PostEntity>().WithMany().HasForeignKey("post_id"),
                    j => j.HasOne<SeriesEntity>().WithMany().HasForeignKey("series_id"),
                    j =>
                    {
                        j.HasKey("series_id", "post_id");
                        j.IndexerProperty<int>("sort_order").HasDefaultValue(0);
                        j.HasIndex("series_id", "sort_order", "post_id")
                            .HasDatabaseName("idx_post_series_series_sort");
                        j.HasIndex("post_id", "series_id")
                            .HasDatabaseName("idx_post_series_post_series");
                    });
        });

        modelBuilder.Entity<SavedPostEntity>(entity =>
        {
            entity.ToTable("saved_posts");
            entity.HasKey(e => new { e.UserId, e.PostId });
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.PostId).HasColumnName("post_id");
            entity.Property(e => e.SavedAt).HasColumnName("saved_at");
            entity.HasOne(e => e.Post)
                .WithMany(e => e.SavedByUsers)
                .HasForeignKey(e => e.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.UserId, e.SavedAt, e.PostId })
                .IsDescending(false, true, true)
                .HasDatabaseName("idx_saved_posts_user_cursor");
        });

        modelBuilder.Entity<PostViewEntity>(entity =>
        {
            entity.ToTable("post_views");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.PostId).HasColumnName("post_id");
            entity.Property(e => e.ViewerId).HasColumnName("viewer_id");
            entity.Property(e => e.IpAddress).HasColumnName("ip_address").HasMaxLength(45);
            entity.Property(e => e.UserAgent).HasColumnName("user_agent");
            entity.Property(e => e.Referrer).HasColumnName("referrer");
            entity.Property(e => e.ViewedAt).HasColumnName("viewed_at");
            entity.Property(e => e.ReadingProgress).HasColumnName("reading_progress").HasDefaultValue(0);
            entity.HasOne(e => e.Post)
                .WithMany(e => e.Views)
                .HasForeignKey(e => e.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.ViewerId, e.ViewedAt, e.PostId })
                .IsDescending(false, true, true)
                .HasFilter("viewer_id IS NOT NULL")
                .HasDatabaseName("idx_post_views_user_history");
            entity.HasIndex(e => e.ViewedAt)
                .IsDescending()
                .HasDatabaseName("idx_post_views_viewed_at");
        });

        modelBuilder.Entity<ShortLinkEntity>(entity =>
        {
            entity.ToTable("short_links");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code).HasColumnName("code").HasMaxLength(50);
            entity.Property(e => e.TargetType).HasColumnName("target_type").HasMaxLength(20);
            entity.Property(e => e.TargetId).HasColumnName("target_id");
            entity.Property(e => e.TargetUrl).HasColumnName("target_url").HasMaxLength(2048);
            entity.Property(e => e.IsShared).HasColumnName("is_shared").HasDefaultValue(false);
            entity.Property(e => e.Note).HasColumnName("note").HasMaxLength(500);
            entity.Property(e => e.UtmSource).HasColumnName("utm_source").HasMaxLength(100);
            entity.Property(e => e.UtmMedium).HasColumnName("utm_medium").HasMaxLength(100);
            entity.Property(e => e.UtmCampaign).HasColumnName("utm_campaign").HasMaxLength(100);
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash").HasMaxLength(200);
            entity.Property(e => e.FailedUnlocks).HasColumnName("failed_unlocks").HasDefaultValue(0);
            entity.Property(e => e.FailedUnlocksSince).HasColumnName("failed_unlocks_since");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true).HasSentinel(true);
            entity.Property(e => e.ClickCount).HasColumnName("click_count").HasDefaultValue(0L);
            entity.Property(e => e.LastClickedAt).HasColumnName("last_clicked_at");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            // Includes deleted links: a code that was handed out must never lead somewhere else.
            entity.HasIndex(e => e.Code).IsUnique().HasDatabaseName("ux_short_links_code");
            entity.HasIndex(e => new { e.TargetType, e.TargetId }).IsUnique()
                .HasFilter("is_shared AND deleted_at IS NULL").HasDatabaseName("ux_short_links_shared_target");
            entity.HasIndex(e => new { e.CreatedAt, e.Id }).IsDescending()
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_short_links_admin_cursor");
            entity.HasIndex(e => new { e.ClickCount, e.Id }).IsDescending()
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_short_links_clicks_cursor");
        });

        modelBuilder.Entity<ShortLinkClickEntity>(entity =>
        {
            entity.ToTable("short_link_clicks");
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd().UseIdentityByDefaultColumn();
            entity.HasIndex(e => e.Id).IsUnique().HasDatabaseName("ux_short_link_clicks_id");
            entity.HasKey(e => new { e.LinkId, e.Day, e.Source, e.Device });
            entity.Property(e => e.LinkId).HasColumnName("link_id");
            entity.Property(e => e.Day).HasColumnName("day");
            entity.Property(e => e.Source).HasColumnName("source").HasMaxLength(20);
            entity.Property(e => e.Device).HasColumnName("device").HasMaxLength(10);
            entity.Property(e => e.Clicks).HasColumnName("clicks");
            entity.HasOne<ShortLinkEntity>().WithMany().HasForeignKey(e => e.LinkId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PostRevisionEntity>(entity =>
        {
            entity.ToTable("post_revisions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.PostId).HasColumnName("post_id");
            entity.Property(e => e.EditorId).HasColumnName("editor_id");
            entity.Property(e => e.RevisionNumber).HasColumnName("revision_number");
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(255);
            entity.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(280);
            entity.Property(e => e.Summary).HasColumnName("summary");
            entity.Property(e => e.Content).HasColumnName("content");
            entity.Property(e => e.ContentType).HasColumnName("content_type").HasMaxLength(50);
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(50);
            entity.Property(e => e.SeoTitle).HasColumnName("seo_title").HasMaxLength(255);
            entity.Property(e => e.SeoDescription).HasColumnName("seo_description");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasOne(e => e.Post).WithMany(e => e.Revisions).HasForeignKey(e => e.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.PostId, e.RevisionNumber }).IsUnique()
                .HasDatabaseName("ux_post_revisions_post_number");
        });

        modelBuilder.Entity<PostSlugRedirectEntity>(entity =>
        {
            entity.ToTable("post_slug_redirects");
            entity.HasKey(e => e.Slug);
            entity.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(280);
            entity.Property(e => e.PostId).HasColumnName("post_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasOne(e => e.Post).WithMany().HasForeignKey(e => e.PostId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CommentLikeEntity>(entity =>
        {
            entity.ToTable("comment_likes");
            entity.Property(e => e.NotifiedAt).HasColumnName("notified_at");
            entity.HasIndex(e => e.CreatedAt).HasFilter("notified_at IS NULL")
                .HasDatabaseName("idx_comment_likes_to_notify");
            entity.HasKey(e => new { e.CommentId, e.UserId });
            entity.Property(e => e.CommentId).HasColumnName("comment_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasOne(e => e.Comment).WithMany(e => e.Likes).HasForeignKey(e => e.CommentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => e.UserId).HasDatabaseName("idx_comment_likes_user");
        });

        modelBuilder.Entity<CommentReportEntity>(entity =>
        {
            entity.ToTable("comment_reports");
            entity.HasKey(e => new { e.CommentId, e.UserId });
            entity.Property(e => e.CommentId).HasColumnName("comment_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Reason).HasColumnName("reason").HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasOne(e => e.Comment).WithMany(e => e.Reports).HasForeignKey(e => e.CommentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => e.UserId).HasDatabaseName("idx_comment_reports_user");
        });

        modelBuilder.Entity<ImportBatchReceiptEntity>(entity =>
        {
            entity.ToTable("import_batch_receipts");
            entity.HasKey(receipt => new { receipt.JobId, receipt.BatchIndex, receipt.ResourceType });
            entity.Property(receipt => receipt.JobId).HasColumnName("job_id");
            entity.Property(receipt => receipt.BatchIndex).HasColumnName("batch_index");
            entity.Property(receipt => receipt.ResourceType).HasColumnName("resource_type").HasMaxLength(50);
            entity.Property(receipt => receipt.RequestHash).HasColumnName("request_hash").HasMaxLength(64);
            entity.Property(receipt => receipt.ResultJson).HasColumnName("result_json").HasColumnType("jsonb");
            entity.Property(receipt => receipt.CreatedAt).HasColumnName("created_at");
        });
    }
}
