---
title_vi: Kiểm duyệt bình luận
title_en: Moderate comments
url: /admin/comments
access: admin
---
How moderation works
- New comments are approved and public immediately. Moderation happens afterwards: check recent comments and hide unsuitable ones.
- There is no automatic spam filter and no setting to require approval first.

Statuses
- "Đã duyệt" (Approved): visible under the article.
- "Chờ duyệt" (Pending): hidden. Comments are not placed here automatically, and the page cannot move a comment back to it.
- "Spam": hidden.
- "Từ chối" (Rejected): hidden.
- The public difference between spam and rejected is none; they only help you sort. The comments report `/admin/reports/comments` adds them together.

Actions
- "Duyệt" (Approve), "Từ chối" (Reject), "Đánh dấu Spam" (Mark Spam): comments update permission. A status can be changed again later.
- Select several to use "Duyệt đã chọn", "Chuyển Spam", "Từ chối đã chọn" or "Xóa đã chọn" (approve, spam, reject or delete selected).
- Delete needs the comments delete permission. The admin area cannot restore a deleted comment; use reject or spam if you may need it again.

Find comments
- Search by content, author, e-mail or post title. Use status tabs, a post ID and a date range. 50 per page.
- The list can be exported (comments read). There is no import.

Not available
- Replying from the admin area, editing the text of a comment, blocking words or addresses, or notifying the writer about a decision.

Repeated abuse by one account
- A person with users update can switch off "Kích hoạt tài khoản" (Account active) in `/admin/users`. The user can then no longer sign in. Comments already posted stay visible until they are moderated.

Comments older than 24 hours that are still pending are counted separately on `/admin` and in `/admin/reports/comments`.
