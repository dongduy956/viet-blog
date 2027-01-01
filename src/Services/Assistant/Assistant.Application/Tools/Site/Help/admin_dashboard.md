---
title_vi: Tổng quan và các trang báo cáo
title_en: Overview and reports
url: /admin
access: admin
---
"Tổng quan" (Overview) `/admin` lists what needs attention, four figures and one sentence per report. "Báo cáo" (Reports) in the menu opens one page per subject. You see only reports for modules you can read.

Reports, page and read permission
- "Bài viết" (Posts) `/admin/reports/posts`, posts: views, new posts, drafts, and the most viewed posts, authors (also needs users read) and categories (also needs categories read).
- "Bình luận" (Comments) `/admin/reports/comments`, comments: waiting for review, waiting over 24 hours, new ones, and the count per status.
- "Thành viên" (Members) `/admin/reports/members`, users: new, active and locked accounts. With roles read, also how many people have each role.
- "Gửi tin" (Broadcasts) `/admin/reports/broadcasts`, notifications: active, new and stopped subscriptions, and recent broadcasts.
- "Thư viện tệp" (File library) `/admin/reports/media`, media: space used, uploads, images without a description, file types.
- "Hệ thống" (System) `/admin/reports/system`, settings: which services run, and everyone's imports and exports with the latest failures.

Using a report
- Choose 7, 14, 30 (default) or 90 days at the top; the choice stays while you move between reports. Days follow Vietnam time and include today. System shows the present moment and has no period.
- The coloured sentence is the conclusion: "Ổn" (Good), "Chưa có gì mới" (Nothing new), "Cần xem" (Take a look) or "Có lỗi" (Problem).
- "Xem số liệu từng ngày" (Show daily figures) under a chart opens the same figures as a table. "Tải CSV" (Download CSV) saves them. System has no CSV.

Easy to misread
- Changes compare with the period of equal length just before. Today is not over yet, so a small fall is normal.
- Views count every opening, so they are not unique visitors.
- Active subscriptions add e-mail and Telegram together; one person can be counted twice.
- Subscribing again overwrites the older dates of that contact.
- "Tiếp nhận" (Accepted) means a message was queued for sending. It does not prove delivery.
- Finished broadcasts, imports and exports are deleted by the nightly clean-up once they are 24 hours old, so those figures cover recent ones only.
- "Đang chạy" (Running) means the service answers. Databases and queues are not checked separately.

Figures can lag by a short time, because reports use synchronised copies of the data.
