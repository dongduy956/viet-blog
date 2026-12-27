using Microsoft.EntityFrameworkCore;
using Media.Domain.Entities;

namespace Media.Infrastructure.Persistence;

public class MediaDbContext : DbContext
{
    public MediaDbContext(DbContextOptions<MediaDbContext> options) : base(options) { }

    public DbSet<MediaFileEntity> MediaFiles => Set<MediaFileEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MediaFileEntity>(entity =>
        {
            entity.ToTable("media_files");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UploaderId).HasColumnName("uploader_id");
            entity.Property(e => e.StorageProvider).HasColumnName("storage_provider").HasMaxLength(50);
            entity.Property(e => e.StorageKey).HasColumnName("storage_key");
            entity.Property(e => e.FileName).HasColumnName("file_name").HasMaxLength(255);
            entity.Property(e => e.OriginalFileName).HasColumnName("original_file_name").HasMaxLength(255);
            entity.Property(e => e.Url).HasColumnName("url");
            entity.Property(e => e.MimeType).HasColumnName("mime_type").HasMaxLength(100);
            entity.Property(e => e.FileSize).HasColumnName("file_size");
            entity.Property(e => e.Width).HasColumnName("width");
            entity.Property(e => e.Height).HasColumnName("height");
            entity.Property(e => e.AltText).HasColumnName("alt_text");
            entity.Property(e => e.Caption).HasColumnName("caption");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            entity.HasIndex(e => e.StorageKey).IsUnique();
            entity.HasIndex(e => new { e.CreatedAt, e.Id }).IsDescending()
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_media_files_admin_cursor");
            entity.HasIndex(e => new { e.UploaderId, e.CreatedAt, e.Id })
                .IsDescending(false, true, true)
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_media_files_uploader_cursor");
        });
    }
}
