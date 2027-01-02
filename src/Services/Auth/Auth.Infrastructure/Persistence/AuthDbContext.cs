using Auth.Domain.Entities;
using Contracts.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Auth.Infrastructure.Persistence;

public class AuthDbContext(DbContextOptions<AuthDbContext> options) : DbContext(options)
{
    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<RoleEntity> Roles => Set<RoleEntity>();
    public DbSet<UserRoleEntity> UserRoles => Set<UserRoleEntity>();
    public DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();
    public DbSet<ModuleEntity> Modules => Set<ModuleEntity>();
    public DbSet<Domain.Entities.ActionEntity> Actions => Set<Domain.Entities.ActionEntity>();
    public DbSet<ModuleActionEntity> ModuleActions => Set<ModuleActionEntity>();
    public DbSet<RolePermissionEntity> RolePermissions => Set<RolePermissionEntity>();
    public DbSet<UserFollowEntity> UserFollows => Set<UserFollowEntity>();
    public DbSet<SettingEntity> Settings => Set<SettingEntity>();
    public DbSet<ImportBatchReceiptEntity> ImportBatchReceipts => Set<ImportBatchReceiptEntity>();

    public DbSet<TwoFactorEntity> TwoFactors => Set<TwoFactorEntity>();
    public DbSet<ExternalLoginEntity> ExternalLogins => Set<ExternalLoginEntity>();
    public DbSet<AuditLogEntity> AuditLogs => Set<AuditLogEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TwoFactorEntity>(entity =>
        {
            entity.ToTable("user_two_factor");
            entity.HasKey(e => e.UserId);
            entity.Property(e => e.UserId).HasColumnName("user_id").ValueGeneratedNever();
            entity.Property(e => e.Secret).HasColumnName("secret").HasMaxLength(64);
            entity.Property(e => e.EnabledAt).HasColumnName("enabled_at");
            entity.Property(e => e.LastUsedStep).HasColumnName("last_used_step");
            entity.Property(e => e.RecoveryCodes).HasColumnName("recovery_codes");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasOne<UserEntity>().WithOne().HasForeignKey<TwoFactorEntity>(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExternalLoginEntity>(entity =>
        {
            entity.ToTable("external_logins");
            entity.HasKey(e => new { e.Provider, e.Subject });
            entity.Property(e => e.Provider).HasColumnName("provider").HasMaxLength(30);
            entity.Property(e => e.Subject).HasColumnName("subject").HasMaxLength(255);
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasOne<UserEntity>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => e.UserId).HasDatabaseName("idx_external_logins_user");
        });

        modelBuilder.Entity<AuditLogEntity>(entity =>
        {
            entity.ToTable("audit_logs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.EventId).HasColumnName("event_id").HasMaxLength(64);
            entity.Property(e => e.ActorId).HasColumnName("actor_id");
            entity.Property(e => e.Action).HasColumnName("action").HasMaxLength(100);
            entity.Property(e => e.Module).HasColumnName("entity_type").HasMaxLength(100);
            entity.Property(e => e.EntityId).HasColumnName("entity_id");
            entity.Property(e => e.Details).HasColumnName("new_values").HasColumnType("jsonb");
            entity.Property(e => e.IpAddress).HasColumnName("ip_address").HasMaxLength(45);
            entity.Property(e => e.UserAgent).HasColumnName("user_agent");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => e.EventId).IsUnique().HasDatabaseName("ux_audit_logs_event");
            entity.HasIndex(e => new { e.CreatedAt, e.Id }).IsDescending().HasDatabaseName("idx_audit_logs_admin_cursor");
            entity.HasIndex(e => new { e.ActorId, e.CreatedAt, e.Id }).IsDescending(false, true, true)
                .HasDatabaseName("idx_audit_logs_actor_cursor");
            entity.HasIndex(e => new { e.Module, e.EntityId, e.CreatedAt, e.Id }).IsDescending(false, false, true, true)
                .HasDatabaseName("idx_audit_logs_entity_cursor");
        });

        modelBuilder.Entity<UserEntity>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Email).HasColumnName("email").HasMaxLength(50);
            entity.Property(e => e.Username).HasColumnName("username").HasMaxLength(30);
            entity.Property(e => e.DisplayName).HasColumnName("display_name").HasMaxLength(150);
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash");
            entity.Property(e => e.AvatarMediaId).HasColumnName("avatar_media_id");
            entity.Property(e => e.Bio).HasColumnName("bio");
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.IsEmailConfirmed).HasColumnName("is_email_confirmed");
            entity.Property(e => e.LastLoginAt).HasColumnName("last_login_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.HasMany(e => e.UserRoles).WithOne(ur => ur.User).HasForeignKey(ur => ur.UserId);
            entity.HasIndex(e => e.Email).IsUnique();
            entity.HasIndex(e => e.Username).IsUnique();
            entity.HasIndex(e => new { e.CreatedAt, e.Id }).IsDescending()
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_users_admin_cursor");
        });

        modelBuilder.Entity<RoleEntity>(entity =>
        {
            entity.ToTable("roles");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code).HasColumnName("code").HasMaxLength(100);
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(150);
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.IsSystem).HasColumnName("is_system");
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.GrantAllPermissions).HasColumnName("grant_all_permissions");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.HasIndex(e => e.Code).IsUnique();
            entity.HasIndex(e => e.Name).IsUnique();
            entity.HasIndex(e => new { e.CreatedAt, e.Id }).IsDescending()
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_roles_admin_cursor");
        });

        modelBuilder.Entity<UserRoleEntity>(entity =>
        {
            entity.ToTable("user_roles");
            entity.HasKey(e => new { e.UserId, e.RoleId });
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.RoleId).HasColumnName("role_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany(u => u.UserRoles).HasForeignKey(e => e.UserId);
            entity.HasOne(e => e.Role).WithMany(r => r.UserRoles).HasForeignKey(e => e.RoleId);
        });

        modelBuilder.Entity<RefreshTokenEntity>(entity =>
        {
            entity.ToTable("refresh_tokens");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TokenHash).HasColumnName("token_hash").HasMaxLength(128);
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.RevokedAt).HasColumnName("revoked_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.CreatedByIp).HasColumnName("created_by_ip").HasMaxLength(45);
            entity.Property(e => e.RevokedByIp).HasColumnName("revoked_by_ip").HasMaxLength(45);
            entity.Property(e => e.ReplacedByTokenHash).HasColumnName("replaced_by_token_hash").HasMaxLength(128);
            entity.HasOne(e => e.User).WithMany(u => u.RefreshTokens).HasForeignKey(e => e.UserId);
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => e.ExpiresAt).HasDatabaseName("idx_refresh_tokens_expires_at");
            entity.HasIndex(e => new { e.CreatedAt, e.Id }).IsDescending()
                .HasDatabaseName("idx_refresh_tokens_session_cursor");
        });

        modelBuilder.Entity<ModuleEntity>(entity =>
        {
            entity.ToTable("modules");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code).HasColumnName("code").HasMaxLength(100);
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(150);
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.HasIndex(e => e.Code).IsUnique();
            entity.HasIndex(e => new { e.SortOrder, e.Id })
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_modules_sort_not_deleted");
        });

        modelBuilder.Entity<global::Auth.Domain.Entities.ActionEntity>(entity =>
        {
            entity.ToTable("actions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code).HasColumnName("code").HasMaxLength(100);
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(150);
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.BitValue).HasColumnName("bit_value");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.HasQueryFilter(e => e.DeletedAt == null);
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.HasIndex(e => e.Code).IsUnique();
            entity.HasIndex(e => e.BitValue).IsUnique();
            entity.HasIndex(e => new { e.SortOrder, e.Id })
                .HasFilter("deleted_at IS NULL").HasDatabaseName("idx_actions_sort_not_deleted");
        });

        modelBuilder.Entity<RolePermissionEntity>(entity =>
        {
            entity.ToTable("role_permissions");
            entity.HasKey(e => new { e.RoleId, e.ModuleId });
            entity.Property(e => e.RoleId).HasColumnName("role_id");
            entity.Property(e => e.ModuleId).HasColumnName("module_id");
            entity.Property(e => e.PermissionMask).HasColumnName("permission_mask");
        });

        modelBuilder.Entity<ModuleActionEntity>(entity =>
        {
            entity.ToTable("module_actions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ModuleId).HasColumnName("module_id");
            entity.Property(e => e.ActionId).HasColumnName("action_id");
            entity.HasOne(e => e.Module).WithMany().HasForeignKey(e => e.ModuleId);
            entity.HasOne(e => e.Action).WithMany().HasForeignKey(e => e.ActionId);
            entity.HasIndex(e => new { e.ModuleId, e.ActionId }).IsUnique().HasDatabaseName("ix_module_actions_module_action");
        });

        modelBuilder.Entity<UserFollowEntity>(entity =>
        {
            entity.ToTable("user_follows");
            entity.Property(e => e.NotifiedAt).HasColumnName("notified_at");
            entity.HasIndex(e => e.CreatedAt).HasFilter("notified_at IS NULL")
                .HasDatabaseName("idx_user_follows_to_notify");
            entity.HasKey(e => new { e.FollowerId, e.FollowingId });
            entity.Property(e => e.FollowerId).HasColumnName("follower_id");
            entity.Property(e => e.FollowingId).HasColumnName("following_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasOne(e => e.Follower)
                .WithMany(e => e.Following)
                .HasForeignKey(e => e.FollowerId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Following)
                .WithMany(e => e.Followers)
                .HasForeignKey(e => e.FollowingId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.FollowingId, e.CreatedAt, e.FollowerId })
                .IsDescending(false, true, true)
                .HasDatabaseName("idx_user_follows_followers");
            entity.HasIndex(e => new { e.FollowerId, e.CreatedAt, e.FollowingId })
                .IsDescending(false, true, true)
                .HasDatabaseName("idx_user_follows_following");
        });

        modelBuilder.Entity<SettingEntity>(entity =>
        {
            entity.ToTable("settings");
            entity.HasKey(e => e.Key);
            entity.Property(e => e.Key).HasColumnName("key").HasMaxLength(150).ValueGeneratedNever();
            entity.Property(e => e.Value).HasColumnName("value");
            entity.Property(e => e.ValueType).HasColumnName("value_type").HasMaxLength(50);
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.IsPublic).HasColumnName("is_public");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");
            entity.HasOne<UserEntity>()
                .WithMany()
                .HasForeignKey(e => e.UpdatedBy)
                .OnDelete(DeleteBehavior.SetNull);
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
