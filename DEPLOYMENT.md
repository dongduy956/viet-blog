# GitLab production deployment

Pipeline behavior:

- A merge request targeting the default branch, or a push/merge commit on that branch, runs backend and frontend unit tests.
- A Git tag builds seven production images, pushes them to the GitLab Container Registry, and deploys that tag to the production VPS.
- Production deployments are serialized with the GitLab `production` resource group.

## GitLab CI/CD variables

Configure these variables in **Settings > CI/CD > Variables**. Mark production credentials as protected so they are available only to protected tags.

| Variable | Required | Description |
| --- | --- | --- |
| `PROD_VPS_HOST` | Yes | VPS hostname or IP address. |
| `PROD_VPS_USER` | Yes | SSH user with permission to run Docker. |
| `PROD_VPS_PORT` | No | SSH port; defaults to `22`. |
| `PROD_DEPLOY_PATH` | No | Deployment directory; defaults to `/opt/blogs`. |
| `PROD_SSH_PRIVATE_KEY` | Yes | Protected file-type variable containing the SSH private key. |
| `PROD_SSH_KNOWN_HOSTS` | Yes | Output of `ssh-keyscan -H -p <port> <host>` stored as a protected variable or file variable. |
| `PROD_JOBS_REALTIME_URL` | Yes | Public HTTPS origin used by browser WebSocket and import/export traffic, for example `https://jobs.example.com`. |

## VPS preparation

1. Install Docker Engine and the Docker Compose plugin.
2. Give `PROD_VPS_USER` permission to run `docker` without an interactive password.
3. Create `PROD_DEPLOY_PATH` and place a production `.env` file there using `.env.example` as the baseline. The pipeline never uploads `.env`.
   Set `IMPORT_ALLOWED_ORIGIN` to the public website origin.
4. Configure a reverse proxy to forward the public site to `127.0.0.1:3000`. Forward the realtime hostname to `127.0.0.1:5006` with WebSocket support.
5. Use a privileged GitLab Runner for the Docker-in-Docker image build jobs.
6. Protect the production tag pattern in GitLab, such as `v*`.

The deployed Compose project binds the web client to `127.0.0.1:3000` by default. Override `CLIENT_BIND_ADDRESS` or `CLIENT_PORT` in the VPS `.env` only when needed.

## Broadcast tracking

Fresh Compose volumes use `_init_db.sh`. The Notification `InitialCreate` migration includes both broadcast tables for new EF-managed databases. EF skips this migration on development databases that already applied its earlier version. If those tables are missing, apply their definitions from the Notification section of `_init_db.sh` before starting the workers.

Jobs publishes its numeric job ID as `BroadcastId` and a one-based recipient position. Notification reserves one delivery per pair. Each delivery has a generated bigint ID referenced by its interactions. The admin report uses the original job ID.

When using a public tracking origin, set `BROADCAST_TRACKING_SIGNING_KEY` in Compose or `BroadcastTracking__SigningKey` for direct .NET runs to a random secret of at least 32 characters. Use the same value on all Notification instances. The Development settings include a local-only value. Public URLs contain a Hashids.net code derived from the delivery ID plus a signature. Changing the key invalidates previously issued links. No public code or signature is stored in the database.

Set `IMPORT_ALLOWED_ORIGIN` to the public HTTPS site origin. Compose defaults `BROADCAST_TRACKING_PUBLIC_URL` to this value. The Next.js image forwards `/b/*` to Notification on HTTP port 5104. A custom tracking origin must proxy the same path, including POST, with caching disabled. Direct .NET runs use `BroadcastTracking__PublicUrl`. If the origin is empty, messages retain their original links and only provider outcomes and Telegram replies can be tracked. Keep previously used origins reachable for sent links.

Check a test broadcast at `/admin/broadcasts/{id}/tracking` with the notifications read permission. Check an email image load, a link redirect preserving the original query, a submitted rating and a direct Telegram reply. Provider acceptance does not confirm inbox delivery. Client privacy settings and automated requests affect measured opens and clicks.

Notification stores destinations, Telegram identifiers and feedback separately from Jobs. Removing Jobs history removes the in-app report entry but keeps the redirect targets and tracking records. Apply the site's retention policy to these tables. Deleting a delivery also deletes its interactions and invalidates its tracked links.

## Release

Create and push a tag after the default branch pipeline succeeds:

```sh
git tag v1.0.0
git push origin v1.0.0
```
