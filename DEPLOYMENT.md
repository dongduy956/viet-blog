# Production deployment

The same pipeline exists for GitLab ([`.gitlab-ci.yml`](.gitlab-ci.yml)) and GitHub ([`ci.yml`](.github/workflows/ci.yml), [`release.yml`](.github/workflows/release.yml)). Both call the scripts in [`scripts/`](scripts).

| Event | What runs |
| --- | --- |
| Merge/pull request to the default branch, or a push to it | Backend tests, and frontend type check, lint, tests and build |
| A Git tag (any tag on GitLab, `v*` on GitHub) | The same checks, then nine production images are built and pushed, then the tag is deployed to the VPS |

- Images go to the GitLab Container Registry, or to `ghcr.io/<owner>/<repository>/<image>` on GitHub.
- The deployment runs only where `PROD_VPS_HOST` is configured. Without it the pipeline passes and only publishes images.
- If you push tags to both platforms, configure `PROD_VPS_HOST` on **one** of them. Otherwise both deploy to the same VPS at the same time.
- Production deployments run one at a time within a platform.

## CI/CD variables

GitLab: **Settings > CI/CD > Variables**. Mark production credentials as protected and protect the tag pattern, such as `v*`. A protected variable is invisible to an unprotected tag, so the deployment would be skipped.

GitHub: **Settings > Secrets and variables > Actions**, at repository level. Use the tab named in the GitHub column. The registry needs no setup.

| Variable | GitHub | Required | Description |
| --- | --- | --- | --- |
| `PROD_JOBS_REALTIME_URL` | Variable | For every tag | Public HTTPS origin used by browser WebSocket and import/export traffic, for example `https://jobs.example.com`. It is built into the client image. |
| `PROD_VPS_HOST` | Secret | To deploy | VPS hostname or IP address. |
| `PROD_VPS_USER` | Secret | To deploy | SSH user with permission to run Docker. |
| `PROD_SSH_PRIVATE_KEY` | Secret | To deploy | SSH private key without a passphrase. On GitLab use a protected file variable. |
| `PROD_SSH_KNOWN_HOSTS` | Secret | To deploy | Output of `ssh-keyscan -H -p <port> <host>`. On GitLab use a protected variable or file variable. |
| `PROD_VPS_PORT` | Variable | No | SSH port; defaults to `22`. |
| `PROD_DEPLOY_PATH` | Variable | No | Deployment directory; defaults to `/opt/blogs`. |

## VPS preparation

1. Install Docker Engine and the Docker Compose plugin.
2. Give `PROD_VPS_USER` permission to run `docker` without an interactive password.
3. Create `PROD_DEPLOY_PATH` and place a production `.env` file there using `.env.example` as the baseline. The pipeline never uploads `.env`.
   Set `IMPORT_ALLOWED_ORIGIN` to the public website origin. Links in e-mails, the sitemap, the RSS feed and the addresses that search engines see use `SITE_URL`, which defaults to the same value.
   Set `CLOUDINARY_CLOUD_NAME`, `CLOUDINARY_API_KEY` and `CLOUDINARY_API_SECRET`. The deployment stops if one is missing. See [Images and files](#images-and-files).
4. Configure a reverse proxy to forward the public site to `127.0.0.1:3000`. Forward the realtime hostname to `127.0.0.1:5006` with WebSocket support.
5. On GitLab, use a privileged runner for the Docker-in-Docker image build jobs. The shared runners of gitlab.com are privileged.

The deployed Compose project binds the web client to `127.0.0.1:3000` by default. Override `CLIENT_BIND_ADDRESS` or `CLIENT_PORT` in the VPS `.env` only when needed.

## Images and files

Media sends uploads to [Cloudinary](https://cloudinary.com), and browsers load them from its CDN. The free plan has 25 credits a month. One credit is 1 GB of storage, 1 GB of bandwidth or 1,000 conversions. A file can have up to 10 MB, and an image up to 25 megapixels.

Free accounts do not deliver PDF files by default. To use them, turn on **Allow delivery of PDF and ZIP files** in the Security settings of the Cloudinary console.

Each file record keeps where the file was saved. Files uploaded before the CDN was set up keep their old `/uploads` address and are not copied. Earlier releases kept them inside the Media container at `/app/uploads`, and replacing the container removes them. If that release holds files you need, copy them out with `docker compose cp media-service:/app/uploads ./uploads-backup` **before** the first deployment of this version.

## Broadcast tracking

Fresh Compose volumes use `_init_db.sh`. The Notification `InitialCreate` migration includes both broadcast tables for new EF-managed databases. EF skips this migration on development databases that already applied its earlier version. If those tables are missing, apply their definitions from the Notification section of `_init_db.sh` before starting the workers.

Jobs publishes its numeric job ID as `BroadcastId` and a one-based recipient position. Notification reserves one delivery per pair. Each delivery has a generated bigint ID referenced by its interactions. The admin report uses the original job ID.

When using a public tracking origin, set `BROADCAST_TRACKING_SIGNING_KEY` in Compose or `BroadcastTracking__SigningKey` for direct .NET runs to a random secret of at least 32 characters. Use the same value on all Notification instances. The Development settings include a local-only value. Public URLs contain a Hashids.net code derived from the delivery ID plus a signature. Changing the key invalidates previously issued links. No public code or signature is stored in the database.

Set `IMPORT_ALLOWED_ORIGIN` to the public HTTPS site origin. Compose defaults `BROADCAST_TRACKING_PUBLIC_URL` to this value. The Next.js image forwards `/b/*` to Notification on HTTP port 5104. A custom tracking origin must proxy the same path, including POST, with caching disabled. Direct .NET runs use `BroadcastTracking__PublicUrl`. If the origin is empty, messages retain their original links and only provider outcomes and Telegram replies can be tracked. Keep previously used origins reachable for sent links.

Check a test broadcast at `/admin/broadcasts/{id}/tracking` with the notifications read permission. Check an email image load, a link redirect preserving the original query, a submitted rating and a direct Telegram reply. Provider acceptance does not confirm inbox delivery. Client privacy settings and automated requests affect measured opens and clicks.

Notification stores destinations, Telegram identifiers and feedback separately from Jobs. Removing Jobs history removes the in-app report entry but keeps the redirect targets and tracking records. Apply the site's retention policy to these tables. Deleting a delivery also deletes its interactions and invalidates its tracked links.

## Short links

Readers open short links at `/s/<code>` on the public site. The Next.js server asks the Gateway and redirects, so the reverse proxy needs no extra rule. Do not cache `/s/*`: the answers carry `Cache-Control: no-store`.

New databases get the tables and the `short_links` permissions from `_init_db.sh`. A deployment does not run Post or Auth migrations, and the Post `InitialCreate` migration is skipped where its earlier version was applied. Before deploying the new version to an existing database, run the same parts of `_init_db.sh` once, in the project root. These commands preserve existing data and can be rerun. Schedule the Post change during a quiet period because PostgreSQL locks the counter table while assigning IDs to existing rows.

```sh
# Tables
sed -n '/^-- Short links: start/,/^-- Short links: end/p' _init_db.sh | docker compose exec -T postgres psql -U postgres -d post -v ON_ERROR_STOP=1
# Reporting tables
sed -n '/^-- BEGIN SHORT LINK REPORTS/,/^-- END SHORT LINK REPORTS/p' _init_reporting_db.sh | docker compose exec -T postgres psql -U postgres -d reporting -v ON_ERROR_STOP=1
# Permissions
sed -n '/^INSERT INTO modules /,/^ON CONFLICT (module_id, action_id)/p' _init_db.sh | docker compose exec -T postgres psql -U postgres -d auth -v ON_ERROR_STOP=1
```

Future updates and deletes carry old values in `before`. Inserts and snapshot records have no previous row. Earlier Kafka messages remain unchanged.

With the tables in place and Kafka Connect, Schema Registry and Elasticsearch ready, rerun the two initialization jobs from this release. For a local Compose installation, run the following commands from the project root.

```sh
docker compose run --rm cdc-init
docker compose run --rm elasticsearch-init
```

Before starting Post or Reporting, have the Kafka administrator provision the compacted topics `post.ShortLinks` and `post.ShortLinkClicks` and any missing CDC topics (`cdc.post.public.short_link_clicks`, `cdc.post.public.short_links`, `cdc.post.public.posts` and `cdc.auth.public.users`).

Check that the `post-cdc` and `auth-cdc` connector tasks are running and that the Post service has `Worker=true`. The first run loads existing links. `ShortLinkKafka` reads changes to links, posts and users and publishes `post.ShortLinks`. `ShortLinkElsSink` updates the `short-links` index. The Post connector excludes `short_links.password_hash`. The search document contains only a flag for password protection.

Run Reporting with `Worker=true`. `ShortLinkClickKafka` backfills existing daily counters and publishes changes to `post.ShortLinkClicks`. Reporting consumes both compacted topics. Check `/admin/reports/short-links` with `short_links` read permission. Compare a browser visit against both the link detail and the report after synchronization. If `post.ShortLinks` has lost its history, rebuild it from Post before relying on totals. Deploy Assistant, Post, Reporting, Gateway and Client together for the chat tools and reports.

Search, filters and filtered exports can lag writes by a few seconds. Verify a new link by searching for its code, then disable it and check the disabled filter. Redirects, statistics and unfiltered lists read PostgreSQL directly.

Roles with full access can use `/admin/short-links` at once. Give other roles the permission "Link rút gọn" in `/admin/permissions`. New rights apply at the next sign-in or within about 15 minutes.

Exported files contain complete addresses based on `SHORT_LINK_PUBLIC_URL`, which defaults to `IMPORT_ALLOWED_ORIGIN`. The same setting stops short links that point to other short links of the site. Direct .NET runs use `ShortLinks__PublicUrl`.

After deploying, create a link in `/admin/short-links`, open it in a private window and check that `/admin/short-links/{id}` counts the open. Each open is stored as a daily count per source and device. No IP address is stored.

## Google sign-in

The Google button appears on the sign-in pages only when `GOOGLE_CLIENT_ID` is set.

1. In the [Google Cloud console](https://console.cloud.google.com/apis/credentials), create an OAuth client ID of type **Web application**. Add the website origin, such as `https://example.com`, under **Authorized JavaScript origins**. The client secret is not needed.
2. Put the client ID in `GOOGLE_CLIENT_ID` in the VPS `.env` and deploy.

The browser loads the button from `accounts.google.com`. Mention this in your privacy policy if your rules require it.

## Two-step sign-in support

Somebody who lost both the phone and the recovery codes cannot sign in. Check who is asking first, then switch two-step sign-in off for that account:

```sh
docker compose exec -T postgres psql -U postgres -d auth -c "DELETE FROM user_two_factor WHERE user_id = <user ID>"
```

The password is still needed afterwards.

## AI assistant

The chat is off in production until you enable it. While it is off or has no key, `GET /api/assistant/status` reports `available: false` and the site shows no chat button.

1. Read the [Gemini API terms](https://ai.google.dev/gemini-api/terms) for the tier you use. On the free tier Google may use questions and answers to improve its products, and human reviewers may read them. The chat tells visitors that questions, and the data needed to answer them, go to an AI provider and asks them not to enter personal information.

   Signed-in people can ask about their own account and staff can ask about everything their permissions allow. E-mail addresses, phone numbers and Telegram accounts are removed first, but names, comments and site figures are sent.
2. Set `AI_API_KEY` and `ASSISTANT_ENABLED=true` in the VPS `.env`, then deploy a tag. To apply it to the release that is already running, use the values of that release:

   ```sh
   APP_IMAGE_PREFIX=<registry image prefix> APP_VERSION=<deployed tag> \
     docker compose -f docker-compose.yml -f docker-compose.production.yml up -d --no-build assistant-service
   ```

3. Ask a question on the public site and check that the answer links to a post. Then ask "Hệ thống có đang chạy ổn không?" in `/admin` and check that every service is healthy. The assistant calls all other services. Last, ask it to create a draft post, press **Xác nhận** on the card, and check that the draft is in `/admin/posts`. Delete the draft afterwards.

To use another provider, set `AI_PROVIDER=openai-compatible`, `AI_MODEL` and `AI_BASE_URL`. The model must support tool calling.

Changes run only after the person confirms them, through `POST /api/assistant/actions`, with that person's own permissions. They do not use the AI quota. The limit is 30 per minute.

Limits are 10 questions per minute per IP address and 200 questions per UTC day for the whole site. The daily count is kept in memory and restarts with the service. Change it with `ASSISTANT_DAILY_QUESTION_LIMIT` to match the quota of your AI account.

The Gateway sees the reverse proxy or the Next.js container as the client address, so by default all visitors share the per-minute limit. To count visitors separately, set `GATEWAY_TRUSTED_PROXY_NETWORK` to the subnet of the Compose network, which `docker network inspect app_default` prints. This applies to every rate limit of the Gateway. Set it only when all of these are true, otherwise a visitor can forge the address and bypass the limits:

- The reverse proxy overwrites `X-Forwarded-For` with the visitor's address and does not append to it.
- Visitors can reach neither the Next.js port nor the Gateway port directly. Keep `CLIENT_BIND_ADDRESS=127.0.0.1`.
- If the proxy is behind a CDN, it restores the visitor's address from the CDN first.

Keep port 5009 of the assistant service internal.

Time-range rankings read `post_views` through the `idx_post_views_viewed_at` index. New databases get it from `_init_db.sh`. A deployment does not run Post migrations, so check an existing database yourself:

```sh
docker compose exec -T postgres psql -U postgres -d post -c "SELECT indexdef FROM pg_indexes WHERE indexname = 'idx_post_views_viewed_at'"
```

If this prints nothing, create the index. Rankings are correct without it, only slower:

```sql
CREATE INDEX CONCURRENTLY IF NOT EXISTS idx_post_views_viewed_at ON post_views (viewed_at);
```

## Uploaded media

Uploads are kept in the `media-data` volume. Releases made before this volume existed kept them inside the container, and replacing the container deletes them. On such a server, copy them out before the next deployment:

```sh
docker cp app-media-service-1:/app/uploads ./uploads-backup
```

After the deployment, put them into the volume:

```sh
docker cp ./uploads-backup/. app-media-service-1:/app/uploads
```

## Backup and restore

Run both scripts in the deployment directory. They use `docker compose`, so the `.env` file of the site must be there.

```sh
sh scripts/backup-postgres.sh /var/backups/vietblog
```

This writes one folder per run with a dump of the Auth, Post, Media, Notification and Jobs databases, and reads every dump back to check it. Folders older than 14 days are removed after a successful backup; change this with `BACKUP_KEEP_DAYS`. The site stays online. The databases are dumped one after another, so changes made during those seconds can be in one dump and not in another.

Run it every night with cron, for example `crontab -e` of the deployment user:

```cron
30 2 * * * cd /opt/blogs && sh scripts/backup-postgres.sh /var/backups/vietblog >> /var/log/vietblog-backup.log 2>&1
```

- **Copy the folders to another machine.** A backup on the same disk does not survive the loss of the server.
- The dumps contain e-mail addresses, password hashes and two-step sign-in keys. Keep them as private as the server.
- Images are not in the databases. Copy them with `docker compose cp media-service:/app/uploads ./uploads-backup`.
- Keep a copy of `.env` in a safe place. Changing the JWT keys signs everybody out, and the other keys are needed for links that were already sent.

To restore:

```sh
sh scripts/restore-postgres.sh /var/backups/vietblog/20270102T023000Z --yes
```

The script loads the whole backup next to the current databases first. If that works, it stops the site and replaces them. Everything written since the backup is lost, including newly created accounts, and accounts deleted since then come back: delete them again. E-mails and Telegram messages still waiting to be sent are lost too.

Search and reports are copies of these databases, so the script empties Kafka, Elasticsearch and the Reporting database. Start the release again to fill them:

```sh
APP_IMAGE_PREFIX=<registry image prefix> APP_VERSION=<deployed tag> sh scripts/deploy-production.sh
```

Then put the images back if needed: `docker compose cp ./uploads-backup/. media-service:/app/uploads`. Try a restore on another machine now and then. That is the only proof that the backups work.

## Database upgrades

A deployment does not change the databases of a running site, and the services do not run Auth, Post or Notification migrations. New databases get everything from `_init_db.sh`.

The release that adds reader notifications, two-step sign-in and the audit log needs new tables and columns, and its services do not work without them. Upgrade an existing site **before** deploying. The previous release keeps working on the upgraded databases.

Before running the reader feature scripts, check the existing tables. Add nullable `notified_at TIMESTAMPTZ` to `user_follows` in Auth and `comment_likes` in Post, and nullable `reply_to_id BIGINT` to `comments` in Post if missing. When adding `notified_at`, mark existing rows as already announced and leave the default for new rows as `NULL`. Create the two partial indexes `idx_user_follows_to_notify` and `idx_comment_likes_to_notify` as defined in `_init_db.sh`.

Copy the new `_init_db.sh` and `scripts/backup-postgres.sh` to the server first. Run these commands from the project root before starting the new services. The temporary defaults mark existing content as already announced. New posts and comments still start with an empty notification timestamp.

```sh
sh scripts/backup-postgres.sh
docker compose exec -T postgres psql -v ON_ERROR_STOP=1 --single-transaction -U postgres -d post -f - <<'SQL'
ALTER TABLE posts ADD COLUMN IF NOT EXISTS notified_at TIMESTAMPTZ DEFAULT now();
ALTER TABLE posts ALTER COLUMN notified_at DROP DEFAULT;
UPDATE posts SET notified_at = NULL WHERE status <> 'published' AND notified_at = now();
ALTER TABLE comments ADD COLUMN IF NOT EXISTS notified_at TIMESTAMPTZ DEFAULT now();
ALTER TABLE comments ALTER COLUMN notified_at DROP DEFAULT;
ALTER TABLE comments ADD COLUMN IF NOT EXISTS edited_at TIMESTAMPTZ;
SQL

for database in auth post notification; do
    sed -n "/^-- Reader features ($database): start/,/^-- Reader features ($database): end/p" _init_db.sh |
        docker compose exec -T postgres psql -v ON_ERROR_STOP=1 --single-transaction -U postgres -d "$database" -f -
done
```

Only sites with replies nested more than one level deep need this additional step. Attach those replies to the first comment of each thread so readers can still see them.

```sh
docker compose exec -T postgres psql -v ON_ERROR_STOP=1 -U postgres -d post <<'SQL'
WITH RECURSIVE threads AS (
    SELECT id, id AS root_id FROM comments WHERE parent_id IS NULL
    UNION ALL
    SELECT c.id, t.root_id FROM comments c JOIN threads t ON c.parent_id = t.id
)
UPDATE comments c SET parent_id = t.root_id FROM threads t
WHERE c.id = t.id AND c.parent_id <> t.root_id;
SQL
```

## Release

Create and push a tag after the default branch pipeline succeeds:

```sh
git tag v1.0.0
git push origin v1.0.0
```

The deployment succeeds when all nine services run without restarting and the site returns posts. Otherwise the job fails and lists the state of each service. The failed release stays in place.

## Roll back

Deploy the previous tag again. Database changes are not reverted.

- GitHub: **Actions > Release > Run workflow**, and choose the tag under **Use workflow from**.
- GitLab: **Build > Pipelines > New pipeline**, and choose the tag.
