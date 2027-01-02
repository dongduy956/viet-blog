---
title_vi: Nhập và xuất dữ liệu
title_en: Import and export
url: /admin
access: admin
---
Use the buttons on each list page.

Export (module read)
- Roles, users, posts, comments, categories, series, tags, newsletter, Telegram subscribers, short links and broadcasts. Not media.
- "Xuất Excel" (.xlsx) or "Xuất CSV (.csv)". All rows matching the current filters are included, not only the visible page.

Import, button "Nhập dữ liệu" (Import), needs module create and update
- Roles, users, posts, categories, series and tags, as CSV or XLSX, up to 2 GB by default.
- Download "Mẫu CSV" or "Mẫu Excel" (template) first. Separate several slugs or roles with `|`.

Columns (* required)
- roles: code*, name*, description, is_active
- users: email*, username*, display_name*, password (required for new users), bio, is_active, role_codes
- categories: name*, slug*, description, parent_slug, sort_order, is_active
- series: title*, slug*, description, cover_media_id, is_active
- tags: name*, slug*, description, is_active
- posts: author_username*, category_slug, title*, slug*, summary, content*, content_type, status, is_featured, tag_slugs, series_slugs

Rules
- A row with an existing key (role code, e-mail or username, slug) updates that item; otherwise it creates one.
- Referenced categories, tags, series and roles must already exist. Roles, tags and series are added, never removed.
- Post status is draft, published or archived; empty means draft for a new post and no change for an existing one. Rows that publish a post or change its status also need posts publish.
- Deleted items cannot be restored by import. System roles are refused.
- Rows that give a user new roles also need roles update and every permission of those roles. Accounts and roles with full access are changed only when a person with full access starts the import. A row that changes a user's e-mail address needs every permission of that user.
- A cell in an XLSX file can hold 32,767 characters; use CSV for longer articles.

Results
- Jobs run in the background: Pending, Processing, Completed, Failed. Valid rows are saved even if others fail. "Tải báo cáo lỗi" (Download error report) lists failed rows; fix and import those again.
- The bell in the top bar shows your last 20 jobs. Only the person who started a job can see and download it.
- Finished jobs and files are removed by the nightly clean-up once they are 24 hours old.
