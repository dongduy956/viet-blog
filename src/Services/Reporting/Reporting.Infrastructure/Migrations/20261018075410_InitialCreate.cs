using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reporting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "report_short_links",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    target_type = table.Column<string>(type: "text", nullable: false),
                    is_shared = table.Column<bool>(type: "boolean", nullable: false),
                    has_password = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    utm_campaign = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_report_short_links", x => x.id));

            migrationBuilder.CreateIndex("idx_report_short_links_time", "report_short_links", "created_at");

            migrationBuilder.CreateTable(
                name: "report_short_link_clicks",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    link_id = table.Column<long>(type: "bigint", nullable: false),
                    day_start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    source = table.Column<string>(type: "text", nullable: false),
                    device = table.Column<string>(type: "text", nullable: false),
                    clicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_report_short_link_clicks", x => x.id));

            migrationBuilder.CreateIndex("idx_report_short_link_clicks_time", "report_short_link_clicks", new[] { "day_start_utc", "link_id" });

            migrationBuilder.CreateTable(
                name: "report_broadcast_jobs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    requested_by = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    progress = table.Column<long>(type: "bigint", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    is_scheduled = table.Column<bool>(type: "boolean", nullable: false),
                    scheduled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    channel = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    subject = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    recipient_count = table.Column<int>(type: "integer", nullable: false),
                    succeeded = table.Column<int>(type: "integer", nullable: false),
                    failed = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_broadcast_jobs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_categories",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_categories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_comments",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    post_id = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_comments", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_media_files",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    mime_type = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    file_size = table.Column<long>(type: "bigint", nullable: false),
                    alt_text = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_media_files", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_newsletter_subscriptions",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    subscribed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    unsubscribed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_newsletter_subscriptions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_post_views",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    post_id = table.Column<long>(type: "bigint", nullable: false),
                    viewed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_post_views", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_posts",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    author_id = table.Column<long>(type: "bigint", nullable: false),
                    category_id = table.Column<long>(type: "bigint", nullable: true),
                    category_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    slug = table.Column<string>(type: "character varying(280)", maxLength: 280, nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    view_count = table.Column<long>(type: "bigint", nullable: false),
                    save_count = table.Column<int>(type: "integer", nullable: false),
                    viewer_count = table.Column<int>(type: "integer", nullable: false),
                    reading_time_minutes = table.Column<int>(type: "integer", nullable: false),
                    is_featured = table.Column<bool>(type: "boolean", nullable: false),
                    published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    category_ids = table.Column<string>(type: "jsonb", nullable: false),
                    category_slugs = table.Column<string>(type: "jsonb", nullable: false),
                    tag_ids = table.Column<string>(type: "jsonb", nullable: false),
                    all_tag_ids = table.Column<string>(type: "jsonb", nullable: false),
                    tag_names = table.Column<string>(type: "jsonb", nullable: false),
                    tag_slugs = table.Column<string>(type: "jsonb", nullable: false),
                    series_ids = table.Column<string>(type: "jsonb", nullable: false),
                    all_series_ids = table.Column<string>(type: "jsonb", nullable: false),
                    series_titles = table.Column<string>(type: "jsonb", nullable: false),
                    saved_by = table.Column<string>(type: "jsonb", nullable: false),
                    viewed_by = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_posts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_roles",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    grant_all_permissions = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_series",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_series", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_tags",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_tags", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_telegram_subscriptions",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    user_id = table.Column<long>(type: "bigint", nullable: true),
                    telegram_user_id = table.Column<long>(type: "bigint", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    subscribed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    unsubscribed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_telegram_subscriptions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_users",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    username = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    last_login_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    entity_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    role_ids = table.Column<string>(type: "jsonb", nullable: false),
                    role_codes = table.Column<string>(type: "jsonb", nullable: false),
                    role_names = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_users", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "idx_report_broadcast_channel_created",
                table: "report_broadcast_jobs",
                columns: new[] { "channel", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_broadcast_scheduled",
                table: "report_broadcast_jobs",
                column: "scheduled_at");

            migrationBuilder.CreateIndex(
                name: "idx_report_broadcast_status_created",
                table: "report_broadcast_jobs",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_categories_active_name",
                table: "report_categories",
                columns: new[] { "is_active", "name" });

            migrationBuilder.CreateIndex(
                name: "idx_report_comments_post_created",
                table: "report_comments",
                columns: new[] { "post_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_comments_status_created",
                table: "report_comments",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_media_created",
                table: "report_media_files",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "idx_report_media_mime_created",
                table: "report_media_files",
                columns: new[] { "mime_type", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_newsletter_active_subscribed",
                table: "report_newsletter_subscriptions",
                columns: new[] { "is_active", "subscribed_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_post_views_post_viewed_at",
                table: "report_post_views",
                columns: new[] { "post_id", "viewed_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_post_views_viewed_at",
                table: "report_post_views",
                column: "viewed_at");

            migrationBuilder.CreateIndex(
                name: "idx_report_posts_featured_created",
                table: "report_posts",
                columns: new[] { "is_featured", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_posts_published",
                table: "report_posts",
                column: "published_at");

            migrationBuilder.CreateIndex(
                name: "idx_report_posts_status_created",
                table: "report_posts",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_roles_code",
                table: "report_roles",
                column: "code");

            migrationBuilder.CreateIndex(
                name: "idx_report_roles_dashboard",
                table: "report_roles",
                columns: new[] { "is_active", "is_system", "grant_all_permissions" });

            migrationBuilder.CreateIndex(
                name: "idx_report_series_active_title",
                table: "report_series",
                columns: new[] { "is_active", "title" });

            migrationBuilder.CreateIndex(
                name: "idx_report_tags_active_name",
                table: "report_tags",
                columns: new[] { "is_active", "name" });

            migrationBuilder.CreateIndex(
                name: "idx_report_telegram_active_subscribed",
                table: "report_telegram_subscriptions",
                columns: new[] { "is_active", "subscribed_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_telegram_user",
                table: "report_telegram_subscriptions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "idx_report_users_active_created",
                table: "report_users",
                columns: new[] { "is_active", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_users_confirmed_created",
                table: "report_users",
                columns: new[] { "is_email_confirmed", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_report_users_last_login",
                table: "report_users",
                column: "last_login_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "report_short_links");
            migrationBuilder.DropTable(name: "report_short_link_clicks");
            migrationBuilder.DropTable(
                name: "report_broadcast_jobs");

            migrationBuilder.DropTable(
                name: "report_categories");

            migrationBuilder.DropTable(
                name: "report_comments");

            migrationBuilder.DropTable(
                name: "report_media_files");

            migrationBuilder.DropTable(
                name: "report_newsletter_subscriptions");

            migrationBuilder.DropTable(
                name: "report_post_views");

            migrationBuilder.DropTable(
                name: "report_posts");

            migrationBuilder.DropTable(
                name: "report_roles");

            migrationBuilder.DropTable(
                name: "report_series");

            migrationBuilder.DropTable(
                name: "report_tags");

            migrationBuilder.DropTable(
                name: "report_telegram_subscriptions");

            migrationBuilder.DropTable(
                name: "report_users");
        }
    }
}
