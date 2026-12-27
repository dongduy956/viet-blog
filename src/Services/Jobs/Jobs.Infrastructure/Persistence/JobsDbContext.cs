using Jobs.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Jobs.Infrastructure.Persistence;

public sealed class JobsDbContext(DbContextOptions<JobsDbContext> options) : DbContext(options)
{
    public DbSet<JobEntity> Jobs => Set<JobEntity>();
    public DbSet<ImportUploadEntity> ImportUploads => Set<ImportUploadEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<JobEntity>();
        entity.ToTable("jobs");
        entity.HasKey(job => job.Id);
        entity.Property(job => job.Id).ValueGeneratedOnAdd();
        entity.Property(job => job.JobType).HasConversion<string>().HasMaxLength(50);
        entity.Property(job => job.Status).HasConversion<string>().HasMaxLength(20);
        entity.Property(job => job.RequestJson).HasColumnType("jsonb");
        entity.Property(job => job.FileName).HasMaxLength(250);
        entity.Property(job => job.FileKey).HasMaxLength(250);
        entity.Property(job => job.ResultJson).HasColumnType("jsonb");
        entity.Property(job => job.Error).HasMaxLength(2000);
        entity.HasIndex(job => new { job.Status, job.CompletedAt });
        entity.HasIndex(job => new
        {
            job.Status,
            job.ScheduledAt,
            job.LeaseExpiresAt,
            job.CreatedAt
        });
        entity.HasIndex(job => new { job.RequestedBy, job.CreatedAt });
        entity.HasIndex(job => new { job.JobType, job.Status, job.CreatedAt });

        var upload = modelBuilder.Entity<ImportUploadEntity>();
        upload.ToTable("import_uploads");
        upload.HasKey(item => item.Id);
        upload.Property(item => item.Id).ValueGeneratedOnAdd();
        upload.Property(item => item.ResourceType).HasMaxLength(50);
        upload.Property(item => item.Format).HasMaxLength(10);
        upload.Property(item => item.OriginalFileName).HasMaxLength(250);
        upload.Property(item => item.ContentType).HasMaxLength(150);
        upload.Property(item => item.PartialFileKey).HasMaxLength(250);
        upload.Property(item => item.FileKey).HasMaxLength(250);
        upload.Property(item => item.Sha256).HasMaxLength(64);
        upload.Property(item => item.Status).HasConversion<string>().HasMaxLength(20);
        upload.HasOne<JobEntity>()
            .WithOne()
            .HasForeignKey<ImportUploadEntity>(item => item.JobId)
            .OnDelete(DeleteBehavior.Cascade);
        upload.HasIndex(item => item.JobId).IsUnique();
        upload.HasIndex(item => new { item.RequestedBy, item.CreatedAt });
        upload.HasIndex(item => new { item.Status, item.UpdatedAt });
    }
}
