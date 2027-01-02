# VietBlog

**English** · [Tiếng Việt](README.vi.md)

VietBlog is a complete blog platform. Readers read and save articles, editors write them, and administrators follow the figures and send newsletters. The site runs in Vietnamese and English and includes an AI assistant.

![Home page](docs/images/en/home.webp)

[Features](#features) · [Getting started](#getting-started) · [How to use it](#how-to-use-it) · [What is inside](#what-is-inside) · [Troubleshooting](#troubleshooting)

## Features

### Readers

- Browse articles by category, author, tag or series, and search with filters.
- Save articles, see your reading history and continue where you stopped.
- Comment, reply, like and report comments. Follow authors, and see new articles and replies under the bell.
- Get the newsletter by email or Telegram, and stop it at any time.
- Sign in with a password or Google, turn on two-step sign-in, change your password and delete your account yourself.
- Switch between Vietnamese and English, and between light and dark, at the top right.

| Reading | Search |
| --- | --- |
| ![Article page](docs/images/en/article.webp) | ![Search page](docs/images/en/search.webp) |

### Editors and administrators

- See what needs attention on the overview, then open a report on posts, comments, members, broadcasts, files or the system.
- Write posts in Markdown with a cover image and search engine details. Save drafts, publish, schedule, look at older versions and restore deleted posts.
- Moderate comments and reader reports, and manage categories, tags, series and the media library.
- Send messages by email or Telegram, now or on a schedule, then see how they performed.
- Create short links such as `/s/summer-sale`, with a QR code and an optional password or expiry date, then see how often they are opened.
- Manage users, control access by role and see who changed what.
- Import and export data as Excel or CSV.

| Overview | Posts |
| --- | --- |
| ![Overview page](docs/images/en/dashboard.webp) | ![Post list](docs/images/en/posts.webp) |
| **Editor** | **Permissions** |
| ![Post editor](docs/images/en/editor.webp) | ![Permissions page](docs/images/en/permissions.webp) |
| **Short links** | **Short link statistics** |
| ![Short link list](docs/images/en/short-links.webp) | ![Short link statistics](docs/images/en/short-link-stats.webp) |

### AI assistant

Press the round button at the bottom right to ask about articles, how the site works or its figures. The assistant can also do things for you, such as saving an article or approving comments. Nothing changes until you press **Confirm**.

![AI assistant](docs/images/en/assistant.webp)

## Getting started

### Install first

- [Docker Desktop](https://www.docker.com/products/docker-desktop/), with about 10 GB of RAM available to Docker
- [Bun](https://bun.sh)
- On Windows: [Git](https://git-scm.com), then run the commands below in **Git Bash**

### Step 1. Create the configuration file

Run this once in the project root. It **overwrites** an existing `.env`, so back yours up first.

```bash
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out jwt.pem 2>/dev/null

cat > .env <<EOF
POSTGRES_PASSWORD=$(openssl rand -hex 16)
EXPORT_SERVICE_KEY=$(openssl rand -hex 32)
MEDIA_UPLOAD_SERVICE_KEY=$(openssl rand -hex 32)
JWT_PRIVATE_KEY="$(cat jwt.pem)"
JWT_PUBLIC_KEY="$(openssl pkey -in jwt.pem -pubout)"
SMTP_USERNAME=demo@example.com
SMTP_PASSWORD=unused
TELEGRAM_BOT_TOKEN=unused
TELEGRAM_POLLING_ENABLED=false
TELEGRAM_WEBHOOK_SECRET_TOKEN=$(openssl rand -hex 16)
AI_API_KEY=
EOF

rm jwt.pem
```

The site runs with this configuration as it is. Four features need real values in `.env`:

| To use | Fill in |
| --- | --- |
| Image CDN | `CLOUDINARY_CLOUD_NAME`, `CLOUDINARY_API_KEY`, `CLOUDINARY_API_SECRET`, free from [Cloudinary](https://cloudinary.com). Without them, images stay in a Docker volume |
| Email, including newsletter confirmation | `SMTP_USERNAME`, `SMTP_PASSWORD` (Gmail with an app password) |
| Telegram bot | `TELEGRAM_BOT_TOKEN`, `TELEGRAM_BOT_USERNAME`, and set `TELEGRAM_POLLING_ENABLED=true` |
| AI assistant | `AI_API_KEY`, free from [Google AI Studio](https://aistudio.google.com/apikey) |
| Google sign-in | `GOOGLE_CLIENT_ID`, see [how to create one](DEPLOYMENT.md#google-sign-in) |

### Step 2. Start the backend

```bash
docker compose up -d --build gateway jobs-service assistant-service cdc-init
```

The first run takes a while because it downloads and builds everything. Later runs are faster. After changing `.env`, run this same command again.

### Step 3. Start the website

```bash
cd src/Client
bun install --frozen-lockfile
bun run dev
```

Open **http://localhost:3000**. Sample articles, authors and comments are already there. The site opens in Vietnamese; press the globe button to switch to English.

### Step 4. Create an administrator

1. Create an account at http://localhost:3000/register.
2. Open a new terminal in the project root. Replace `you@example.com` with the email you registered, then run:

   ```bash
   docker compose exec postgres psql -U postgres -d auth -c "INSERT INTO user_roles (user_id, role_id) SELECT u.id, r.id FROM users u, roles r WHERE u.email = 'you@example.com' AND r.code = 'admin'"
   ```

   `INSERT 0 1` means it worked. `INSERT 0 0` means the email does not match.
3. Sign in at http://localhost:3000/admin/login.

### Stop and restart

| To | Run in the project root |
| --- | --- |
| Stop and keep the data | `docker compose stop` |
| Start again | `docker compose start` |
| Delete everything and start over | `docker compose down -v` (**all data is lost**) |

## How to use it

| You want to | Do this |
| --- | --- |
| Find an article | Open `/tim-kiem` or press `Ctrl+K` |
| See saved articles and reading history | Open `/bai-viet-cua-toi` |
| Edit your profile, connect Telegram | Open `/ca-nhan` |
| Change your password, turn on two-step sign-in, delete your account | Open `/ca-nhan/bao-mat` |
| See what needs attention | Open `/admin` |
| See detailed figures | Open **Reports** in the admin menu and pick a subject. **Download CSV** saves the daily figures |
| Check whether a service is down | Open `/admin/reports/system` |
| Write a post | Open `/admin/posts/new`, enter a title and content, press **Publish**. To publish later, set **Publication time** and press **Schedule** |
| Get a deleted post back | Open `/admin/posts/trash` and press **Restore** |
| Moderate comments | Open `/admin/comments`. To approve comments before they are shown, switch that on in `/admin/settings/general` |
| Message subscribers | Open `/admin/newsletter-subscriptions/broadcast` |
| Shorten a URL in chat | Ask the assistant to shorten `https://example.org/news` and confirm the card. Copy the link or download its QR code. |
| Compare link activity across periods | Open `/admin/reports/short-links` or ask the assistant for opens by day, device, source or campaign. |
| Create a short link or see its opens | Open `/admin/short-links` |
| Let someone else write | Open `/admin/permissions`, pick the user and assign a role |
| See who changed what | Open `/admin/audit-logs` |
| Import or export Excel | Press **Import** or **Export Excel** on a list page |
| Change the site name ("App" by default), logo, contact and social links, comment rules or SEO | Open `/admin/settings/general` |

A post you just published can take a few seconds to appear on the home page and in search.

## What is inside

```mermaid
flowchart LR
    U[Browser] --> C[Website<br/>Next.js]
    C --> G[Gateway]
    G --> S[7 .NET services]
    S --> D[(PostgreSQL)]
    D -->|Kafka| E[(Search<br/>and reports)]
```

| Service | Responsible for |
| --- | --- |
| Auth | Accounts, sign-in, permissions |
| Post | Posts, categories, comments, views, short links |
| Media | Images and uploaded files |
| Notification | Sending email and Telegram messages |
| Jobs | File import and export, bulk messages |
| Reporting | Overview and report figures, service status |
| Assistant | AI assistant |

## Troubleshooting

| What you see | What to do |
| --- | --- |
| `Set POSTGRES_PASSWORD` or `Set JWT_...` | There is no `.env` in the project root. Repeat Step 1. |
| `port is already allocated` | Another program uses that port. Close it and repeat Step 2. |
| The site opens but has no articles | The sample data is still loading. Wait a moment and reload. |
| `/admin` shows 403 | The account has no permission yet. Do Step 4, then sign out and in again. |
| Short links or their search fail after an upgrade | Follow [Deployment](DEPLOYMENT.md#short-links) to add the tables and permissions and rerun the CDC and Elasticsearch setup. Use Git Bash on Windows. Search updates can take a few seconds. |
| Errors after updating the code while keeping the data | The databases need the [upgrade commands](DEPLOYMENT.md#database-upgrades). |
| No AI assistant button | `AI_API_KEY` is empty. Fill it in and repeat Step 2. |

For anything else, run `docker compose ps -a` to find a service that is not `Up`, then read its errors with `docker compose logs --tail 50 <service-name>`. `cdc-init` and `elasticsearch-init` showing `Exited (0)` is normal.

## For developers

These documents are mostly in Vietnamese.

- [Running, debugging and testing](docs/development.md)
- [Project map](docs/project-map.md)
- [Admin reports and how figures are counted](docs/reports.md)
- [Deployment](DEPLOYMENT.md)
- [Monitoring](observability/README.md)
