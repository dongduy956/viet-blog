---
title_vi: Hệ thống hoạt động thế nào
title_en: How the system works
url: /admin
access: admin
---
Parts
- Website: the Next.js client, for readers and for the admin area.
- Gateway: the single entrance for the website. It checks sign-in and permissions and limits traffic.
- Services: Auth (users, roles, settings, follows, audit log), Post (posts, taxonomy, comments, reading activity), Media (files), Notification (newsletter, Telegram, notifications under the bell), Jobs (import, export, broadcasts), Reporting (overview and reports) and Assistant (this AI chat).
- Each service except Assistant has its own PostgreSQL database. Assistant stores no data of its own; it asks the other services.

How data travels
1. A change is saved in the database of the owning service.
2. The change is captured and sent through Kafka.
3. It updates Elasticsearch, used by search and many lists, and the copies used by the reports.
- This usually takes a short moment, but it is not instant.

What this means in practice
- A post that was just published, edited or unpublished may appear late in search, on the home page or in lists. Wait and reload before repeating the action.
- Dashboard figures may differ slightly from the admin lists for a short time.
- If search or reports stay behind for a long time while editing still works, the synchronisation may have stopped. Tell the technical team which page and which record is affected.

Background work
- Imports, exports and broadcasts run as jobs, so the page can be closed once an import file has finished uploading. Every night at 00:00 Vietnam time, finished jobs older than 24 hours are removed with their files, including finished broadcasts.

Request limits
- About 100 requests per minute for the same address and function; the assistant allows 10 questions per minute. Exceeding it gives error 429: wait a minute.
- A request can be at most 32 MB; large imports are sent in parts.

Permissions
- They are stored in the sign-in token, which lasts 15 minutes and is renewed automatically. That is why role changes are not always immediate.

Time
- Days in the reports and in broadcast tracking follow Vietnam time.
