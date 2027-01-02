---
title_vi: Tổng quan khu vực quản trị
title_en: Admin area overview
url: /admin
access: admin
---
Open `/admin`. Not signed in leads to `/admin/login`; a missing permission leads to `/admin/403`. Menu items you may not open are hidden. Ctrl+K or Cmd+K opens "Nhảy nhanh" (Quick jump).

Menu, page and permission needed to open it
- "Tổng quan" (Dashboard) `/admin`: any one read permission. Shows only what you can read.
- "Báo cáo" (Reports): `/admin/reports/posts`, `/admin/reports/comments`, `/admin/reports/media`: read on the same module. `/admin/reports/short-links` needs short_links read. `/admin/reports/members`: users read. `/admin/reports/broadcasts`: notifications read. `/admin/reports/system`: settings read.
- "Bài viết" (Posts) `/admin/posts`: posts read. `/admin/posts/new`: posts create. Deleted posts are in "Thùng rác" (Trash) `/admin/posts/trash`, opened from the list: posts delete.
- "Bình luận" (Comments) `/admin/comments`: comments read.
- "Phân loại" (Taxonomy): `/admin/categories`, `/admin/tags`, `/admin/series`: read on categories, tags or series.
- "Thư viện media" (Media library) `/admin/media`: media read.
- "Link rút gọn" (Short links) `/admin/short-links`: short_links read.
- "Độc giả & phát tin" (Audience & broadcasts): `/admin/newsletter-subscriptions`, `/admin/telegram-subscriptions`, `/admin/broadcasts` (sending history): notifications read. Compose page `/admin/newsletter-subscriptions/broadcast`: notifications update.
- "Bảo mật & phân quyền" (Security & access): `/admin/users`: users read. `/admin/roles` and `/admin/permissions`: roles read. "Nhật ký thao tác" (Audit log) `/admin/audit-logs`: audit_logs read.
- "Cấu hình hệ thống" (Settings): `/admin/settings/general`: settings read. `/admin/settings/profile`, your own profile: any one read permission.

Actions inside a page need their own permission
- Create, update and delete are separate from read. Exports need read; imports need both create and update.

Notifications bell
- The bell in the top bar lists your own last 20 import and export jobs, with "Tải lại" (Download) and "Tải lỗi" (Errors). It does not report comments, new users or broadcasts.

Audit log
- `/admin/audit-logs` lists who changed what in the admin area and when: posts, comments, taxonomy, media, users, roles, settings, subscribers, broadcasts and exports. Filter by area, person ID and date. "Chi tiết" (Details) shows the address, the browser and the data that was sent, without passwords and files.
- Entries cannot be edited or deleted there. Viewing a page is not recorded, and nothing from before this feature was added is listed.

Your own profile
- `/admin/settings/profile`: full name (up to 150 characters), username, e-mail, bio (up to 1,000) and avatar (JPG, PNG or WebP, up to 2 MB). Press "Lưu hồ sơ" (Save profile).
- "Mật khẩu và bảo mật" on that page opens `/ca-nhan/bao-mat`, where you change your password and switch on two-step sign-in.
