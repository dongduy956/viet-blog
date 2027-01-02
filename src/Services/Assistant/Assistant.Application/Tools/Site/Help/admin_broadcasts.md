---
title_vi: Soạn và theo dõi tin gửi
title_en: Broadcasts and tracking
url: /admin/broadcasts
access: admin
---
Create: `/admin/newsletter-subscriptions/broadcast` "Soạn tin" (Compose), needs notifications update.
- Choose Email or Telegram. Switching channel clears recipients and content.
- 1 to 500 recipients, picked with "Chọn từ danh sách" (active subscribers) or typed. There is no "send to all" button.
- Subject up to 500 characters. E-mail has a visual mode with presets and an advanced HTML mode. Telegram is plain text; subject and content together up to 4,096 characters.
- A live preview shows the result for a chosen recipient.
- Variables (Liquid): `{{ recipient.displayName }}`, `{{ recipient.email }}`, `{{ recipient.address }}`, `{{ recipient.id }}`, `{{ broadcast.subject }}`, `{{ broadcast.channel }}`, `{{ broadcast.createdAtUtc }}`, and `if` conditions.
- "Gửi ngay" (Send now) or "Hẹn giờ" (Schedule).
- After creation a broadcast cannot be edited. While it is still waiting, it can be cancelled: open it in `/admin/broadcasts` and press "Hủy lịch gửi" (Cancel sending; notifications update). Once sending has started it cannot be stopped.
- Every newsletter e-mail automatically gets a personal link to unsubscribe. People who unsubscribed are skipped when the broadcast is sent, even if they were on the list.

Statuses: "Chờ gửi" (Pending), "Đang gửi" (Processing), "Hoàn tất" (Completed), "Thất bại" (Failed), "Đã hủy" (Cancelled)
- Completed means the messages were accepted for sending, not that they reached the inbox. Failed means every recipient failed.

History `/admin/broadcasts`
- Search is by campaign ID only. Filter by status, schedule type and date. Finished campaigns can be deleted (notifications delete).
- Important: the nightly clean-up (00:00 Vietnam time) removes campaigns finished more than 24 hours earlier, with their recipient list and report page. Export or note the results the same day.

Tracking ("Hiệu quả")
- Open rate (e-mail only) is an estimate: blocked images hide opens, and mail services may open images automatically.
- Click rate, click-to-open rate, response rate, average rating 1 to 5, responses per person, clicks per link and daily activity.
- Telegram has no open tracking. A response counts only when the person uses Reply on the message; emoji reactions do not count.
- Tracking needs a public site address to be configured.

Newsletters are never sent automatically when a post is published. Followers of the author only get a notification under the bell on the site.
