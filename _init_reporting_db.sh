#!/bin/sh
set -eu

# Bootstrap the Reporting read-model schema from its EF Core initial migration.
# This script is safe to rerun because the generated SQL checks __EFMigrationsHistory.
bootstrap_db="${POSTGRES_DB:-postgres}"
if ! psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$bootstrap_db" -Atc \
    "SELECT 1 FROM pg_database WHERE datname = 'reporting'" | grep -q 1; then
    psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$bootstrap_db" \
        -c 'CREATE DATABASE reporting'
fi

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname reporting <<'EOSQL'
CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_broadcast_jobs (
        id bigint NOT NULL,
        requested_by bigint NOT NULL,
        status character varying(50) NOT NULL,
        progress bigint NOT NULL,
        attempts integer NOT NULL,
        is_scheduled boolean NOT NULL,
        scheduled_at timestamp with time zone,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone NOT NULL,
        started_at timestamp with time zone,
        completed_at timestamp with time zone,
        channel character varying(50) NOT NULL,
        subject character varying(500) NOT NULL,
        recipient_count integer NOT NULL,
        succeeded integer NOT NULL,
        failed integer NOT NULL,
        CONSTRAINT "PK_report_broadcast_jobs" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_categories (
        id bigint NOT NULL,
        name character varying(150) NOT NULL,
        is_active boolean NOT NULL,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_report_categories" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_comments (
        id bigint NOT NULL,
        post_id bigint NOT NULL,
        status character varying(50) NOT NULL,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_report_comments" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_media_files (
        id bigint NOT NULL,
        mime_type character varying(255) NOT NULL,
        file_size bigint NOT NULL,
        alt_text text,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone,
        CONSTRAINT "PK_report_media_files" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_newsletter_subscriptions (
        id bigint NOT NULL,
        email character varying(320) NOT NULL,
        is_active boolean NOT NULL,
        subscribed_at timestamp with time zone NOT NULL,
        unsubscribed_at timestamp with time zone,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_report_newsletter_subscriptions" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_post_views (
        id bigint NOT NULL,
        post_id bigint NOT NULL,
        viewed_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_report_post_views" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_posts (
        id bigint NOT NULL,
        author_id bigint NOT NULL,
        category_id bigint,
        category_name character varying(150),
        title character varying(255) NOT NULL,
        slug character varying(280) NOT NULL,
        status character varying(50) NOT NULL,
        view_count bigint NOT NULL,
        save_count integer NOT NULL,
        viewer_count integer NOT NULL,
        reading_time_minutes integer NOT NULL,
        is_featured boolean NOT NULL,
        published_at timestamp with time zone,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone NOT NULL,
        category_ids jsonb NOT NULL,
        category_slugs jsonb NOT NULL,
        tag_ids jsonb NOT NULL,
        all_tag_ids jsonb NOT NULL,
        tag_names jsonb NOT NULL,
        tag_slugs jsonb NOT NULL,
        series_ids jsonb NOT NULL,
        all_series_ids jsonb NOT NULL,
        series_titles jsonb NOT NULL,
        saved_by jsonb NOT NULL,
        viewed_by jsonb NOT NULL,
        CONSTRAINT "PK_report_posts" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_roles (
        id bigint NOT NULL,
        code character varying(100) NOT NULL,
        name character varying(150) NOT NULL,
        is_system boolean NOT NULL,
        is_active boolean NOT NULL,
        grant_all_permissions boolean NOT NULL,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_report_roles" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_series (
        id bigint NOT NULL,
        title character varying(255) NOT NULL,
        is_active boolean NOT NULL,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_report_series" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_tags (
        id bigint NOT NULL,
        name character varying(150) NOT NULL,
        is_active boolean NOT NULL,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_report_tags" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_telegram_subscriptions (
        id bigint NOT NULL,
        user_id bigint,
        telegram_user_id bigint NOT NULL,
        is_active boolean NOT NULL,
        subscribed_at timestamp with time zone NOT NULL,
        unsubscribed_at timestamp with time zone,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone NOT NULL,
        CONSTRAINT "PK_report_telegram_subscriptions" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE TABLE report_users (
        id bigint NOT NULL,
        email character varying(320) NOT NULL,
        username character varying(100) NOT NULL,
        display_name character varying(150) NOT NULL,
        is_active boolean NOT NULL,
        is_email_confirmed boolean NOT NULL,
        last_login_at timestamp with time zone,
        created_at timestamp with time zone NOT NULL,
        entity_updated_at timestamp with time zone NOT NULL,
        role_ids jsonb NOT NULL,
        role_codes jsonb NOT NULL,
        role_names jsonb NOT NULL,
        CONSTRAINT "PK_report_users" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_broadcast_channel_created ON report_broadcast_jobs (channel, created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_broadcast_scheduled ON report_broadcast_jobs (scheduled_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_broadcast_status_created ON report_broadcast_jobs (status, created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_categories_active_name ON report_categories (is_active, name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_comments_post_created ON report_comments (post_id, created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_comments_status_created ON report_comments (status, created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_media_created ON report_media_files (created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_media_mime_created ON report_media_files (mime_type, created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_newsletter_active_subscribed ON report_newsletter_subscriptions (is_active, subscribed_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_post_views_post_viewed_at ON report_post_views (post_id, viewed_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_post_views_viewed_at ON report_post_views (viewed_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_posts_featured_created ON report_posts (is_featured, created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_posts_published ON report_posts (published_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_posts_status_created ON report_posts (status, created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_roles_code ON report_roles (code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_roles_dashboard ON report_roles (is_active, is_system, grant_all_permissions);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_series_active_title ON report_series (is_active, title);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_tags_active_name ON report_tags (is_active, name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_telegram_active_subscribed ON report_telegram_subscriptions (is_active, subscribed_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_telegram_user ON report_telegram_subscriptions (user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_users_active_created ON report_users (is_active, created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_users_confirmed_created ON report_users (is_email_confirmed, created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    CREATE INDEX idx_report_users_last_login ON report_users (last_login_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018075410_InitialCreate') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261018075410_InitialCreate', '10.0.12');
    END IF;
END $EF$;
-- BEGIN SHORT LINK REPORTS
CREATE TABLE IF NOT EXISTS report_short_links (
    id bigint NOT NULL,
    code text NOT NULL,
    target_type text NOT NULL,
    is_shared boolean NOT NULL,
    has_password boolean NOT NULL,
    is_active boolean NOT NULL,
    expires_at timestamp with time zone,
    utm_campaign text NOT NULL,
    created_at timestamp with time zone NOT NULL,
    CONSTRAINT "PK_report_short_links" PRIMARY KEY (id)
);
CREATE INDEX IF NOT EXISTS idx_report_short_links_time ON report_short_links (created_at);

CREATE TABLE IF NOT EXISTS report_short_link_clicks (
    id bigint NOT NULL,
    link_id bigint NOT NULL,
    day_start_utc timestamp with time zone NOT NULL,
    source text NOT NULL,
    device text NOT NULL,
    clicks bigint NOT NULL,
    CONSTRAINT "PK_report_short_link_clicks" PRIMARY KEY (id)
);
CREATE INDEX IF NOT EXISTS idx_report_short_link_clicks_time ON report_short_link_clicks (day_start_utc, link_id);

-- END SHORT LINK REPORTS
COMMIT;
EOSQL

echo "Reporting database schema initialized successfully"
