using Microsoft.EntityFrameworkCore;
using Notification.Domain.Entities;

namespace Notification.Infrastructure.Persistence;

public class NotificationDbContext : DbContext
{
    public NotificationDbContext(DbContextOptions<NotificationDbContext> options) : base(options) { }

    public DbSet<TelegramSubscriptionEntity> TelegramSubscriptions => Set<TelegramSubscriptionEntity>();
    public DbSet<TelegramConnectTokenEntity> TelegramConnectTokens => Set<TelegramConnectTokenEntity>();
    public DbSet<NewsletterSubscriptionEntity> NewsletterSubscriptions => Set<NewsletterSubscriptionEntity>();
    public DbSet<BroadcastDelivery> BroadcastDeliveries => Set<BroadcastDelivery>();
    public DbSet<BroadcastInteraction> BroadcastInteractions => Set<BroadcastInteraction>();
    public DbSet<UserNotificationEntity> UserNotifications => Set<UserNotificationEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserNotificationEntity>(entity =>
        {
            entity.ToTable("user_notifications");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.RecipientId).HasColumnName("recipient_id");
            entity.Property(e => e.EventId).HasColumnName("event_id").HasMaxLength(100);
            entity.Property(e => e.Kind).HasColumnName("kind").HasMaxLength(30);
            entity.Property(e => e.ActorName).HasColumnName("actor_name").HasMaxLength(150);
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(255);
            entity.Property(e => e.Url).HasColumnName("url").HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.ReadAt).HasColumnName("read_at");
            entity.HasIndex(e => new { e.RecipientId, e.EventId }).IsUnique()
                .HasDatabaseName("ux_user_notifications_event");
            entity.HasIndex(e => new { e.RecipientId, e.Id }).IsDescending(false, true)
                .HasDatabaseName("idx_user_notifications_recipient");
            entity.HasIndex(e => e.RecipientId).HasFilter("read_at IS NULL")
                .HasDatabaseName("idx_user_notifications_unread");
        });

        modelBuilder.Entity<BroadcastDelivery>(entity =>
        {
            entity.ToTable("broadcast_deliveries");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.BroadcastId, e.Position }).IsUnique();
            entity.HasIndex(e => new { e.ChatId, e.MessageId }).IsUnique();
            entity.Property(e => e.Id).HasColumnName("id").UseIdentityByDefaultColumn();
            entity.Property(e => e.BroadcastId).HasColumnName("broadcast_id");
            entity.Property(e => e.Position).HasColumnName("position");
            entity.Property(e => e.ChatId).HasColumnName("chat_id");
            entity.Property(e => e.MessageId).HasColumnName("message_id");
            entity.Property(e => e.Links).HasColumnName("links");
            entity.Property(e => e.WebTracking).HasColumnName("web_tracking");
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(12);
            entity.Property(e => e.AttemptAt).HasColumnName("attempt_at").IsConcurrencyToken();
            entity.Property(e => e.SentAt).HasColumnName("sent_at");
        });

        modelBuilder.Entity<BroadcastInteraction>(entity =>
        {
            entity.ToTable("broadcast_interactions");
            entity.HasKey(e => e.Id);
            entity.HasOne<BroadcastDelivery>().WithMany().HasForeignKey(e => e.DeliveryId);
            entity.HasIndex(e => new { e.DeliveryId, e.ReplyId }).IsUnique();
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.DeliveryId).HasColumnName("delivery_id");
            entity.Property(e => e.At).HasColumnName("at");
            entity.Property(e => e.Kind).HasColumnName("kind").HasMaxLength(10);
            entity.Property(e => e.Link).HasColumnName("link");
            entity.Property(e => e.ReplyId).HasColumnName("reply_id");
            entity.Property(e => e.Rating).HasColumnName("rating");
            entity.Property(e => e.Feedback).HasColumnName("feedback").HasMaxLength(1000);
        });

        modelBuilder.Entity<TelegramSubscriptionEntity>(entity =>
        {
            entity.ToTable("telegram_subscriptions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TelegramUserId).HasColumnName("telegram_user_id");
            entity.Property(e => e.TelegramUsername).HasColumnName("telegram_username").HasMaxLength(100);
            entity.Property(e => e.FirstName).HasColumnName("first_name").HasMaxLength(150);
            entity.Property(e => e.LastName).HasColumnName("last_name").HasMaxLength(150);
            entity.Property(e => e.LanguageCode).HasColumnName("language_code").HasMaxLength(20);
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.SubscribedAt).HasColumnName("subscribed_at");
            entity.Property(e => e.UnsubscribedAt).HasColumnName("unsubscribed_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.HasIndex(e => e.UserId).IsUnique()
                .HasFilter("user_id IS NOT NULL")
                .HasDatabaseName("ux_telegram_subscriptions_user");
            entity.HasIndex(e => e.TelegramUserId).IsUnique()
                .HasDatabaseName("ux_telegram_subscriptions_telegram_user");
            entity.HasIndex(e => new { e.IsActive, e.SubscribedAt, e.Id })
                .IsDescending(false, true, true)
                .HasDatabaseName("idx_telegram_subscriptions_active_cursor");
        });

        modelBuilder.Entity<TelegramConnectTokenEntity>(entity =>
        {
            entity.ToTable("telegram_connect_tokens");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TokenHash).HasColumnName("token_hash").HasMaxLength(128);
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.UsedAt).HasColumnName("used_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.CreatedAt, e.Id })
                .IsDescending(false, true, true)
                .HasDatabaseName("idx_telegram_connect_tokens_user_cursor");
            entity.HasIndex(e => new { e.ExpiresAt, e.Id })
                .HasFilter("used_at IS NULL").HasDatabaseName("idx_telegram_connect_tokens_available");
        });

        modelBuilder.Entity<NewsletterSubscriptionEntity>(entity =>
        {
            entity.ToTable("newsletter_subscriptions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Email).HasColumnName("email").HasMaxLength(320);
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.SubscribedAt).HasColumnName("subscribed_at");
            entity.Property(e => e.UnsubscribedAt).HasColumnName("unsubscribed_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.HasIndex(e => e.Email).IsUnique();
            entity.HasIndex(e => new { e.IsActive, e.SubscribedAt, e.Id })
                .IsDescending(false, true, true)
                .HasDatabaseName("idx_newsletter_subscriptions_active_cursor");
        });
    }
}
