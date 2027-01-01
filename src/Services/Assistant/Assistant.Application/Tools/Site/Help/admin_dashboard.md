---
title_vi: Số liệu trên trang tổng quan
title_en: Dashboard figures
url: /admin
access: admin
---
`/admin`: choose 7, 14, 30 (default) or 90 days. Days follow UTC and include today. Views: "Toàn cảnh" (Overview), "Nội dung & Độc giả" (Content & Audience), "Vận hành" (Operations). You see only modules you can read. The daily table can be saved as CSV.

Current totals, not limited to the period
- "Tổng bài viết" (Posts): all posts, with published and draft counts.
- "Tổng lượt xem" (Total views): sum of all post view counters. Every opening counts, so these are not unique visitors.
- "Chờ duyệt" (Pending): comments with status pending. New comments are approved at once, so this is normally low.
- "Thành viên" (Members): all accounts and the share that is active, plus new ones in the period.
- Top performing posts use all-time views. Top categories, tags and series are ranked by number of posts.

Within the period
- Activity chart: views by day, posts by publish date, comments by creation date, each compared with the previous period of equal length.
- Ranking by views in the period: posts, authors (also needs users read) and categories.
- New posts are counted by creation date.
- Member growth: new accounts per day.

Easy to misread
- "Đăng nhập lần cuối" (Last login) groups users by their latest sign-in only. It is not the number of sign-ins per day.
- "Đã xác thực" (Verified) stays at 0 for normal accounts, because the site has no e-mail verification.
- Subscriptions and stops use the latest date stored for each contact, so subscribing again overwrites older dates.
- Active subscriptions add e-mail and Telegram together; one person can be counted twice.
- "Tỷ lệ tiếp nhận" (Queue success) is messages accepted for sending divided by accepted plus failed. It does not prove delivery.
- Campaign counts cover only campaigns still stored; finished ones are removed by the nightly clean-up.
- The import/export summary covers your own jobs.

Figures can lag by a short time, because reports use synchronised copies of the data.
