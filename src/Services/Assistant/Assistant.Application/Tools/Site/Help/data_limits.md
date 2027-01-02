---
title_vi: Dữ liệu và tính năng không có
title_en: What the system does not record or do
url: /admin
access: admin
---
Use this list when a figure or function is missing. Each line gives the nearest alternative.

Audience
- No unique visitors or country. Available: views per post, author, category and day.
- No traffic source or device for pages. Available: both for opens of a short link, in `/admin/short-links`.
- No record of search keywords. Available: most viewed posts.
- No sign-in history, devices or IP addresses. Available: each user's last sign-in.
- No exact reading time. Available: an estimate from scroll progress.

History and recovery
- Who changed what is in `/admin/audit-logs`, starting from the day that page was added. Exports are recorded too; viewing a page is not.
- Older versions: the last 50 of each post's title, summary and content. Other kinds of items have none.
- Restore: only for posts, in `/admin/posts/trash`. For a user, category, tag or series, deactivate it instead of deleting; for a comment, reject it.
- A post’s old address redirects to its new slug. Short links to the post also keep working.
- Finished broadcasts, imports and exports are not kept long: the nightly clean-up removes those older than 24 hours. Export results the same day.

Content
- No SEO keywords field, and no editing by several people at the same time.
- No scheduled unpublishing. Posts and broadcasts can be scheduled to go out, not to come down.

Comments and readers
- Replies have one level. No automatic spam filter and no blocking of words or addresses. Available: approval before publishing, and reports by readers in `/admin/comments`.
- Notifications about replies, comments and new posts of followed authors appear under the bell on the site only, not by e-mail or Telegram. They are kept for 180 days. Nobody is told about a new follower.
- No private messages between users and no contact form. Available: e-mail on `/lien-he`.

Newsletter
- No automatic newsletter, segments or "send to all"; at most 500 recipients per broadcast.
- No editing of a broadcast after it was created. It can be cancelled while it is waiting.
- No proof of delivery. Available: accepted and failed counts, estimated opens, clicks and responses.

Accounts
- No Facebook or Apple sign-in. Available: password, Google when it is configured, two-step sign-in with an app, and a code by e-mail for staff.
- No way to force two-step sign-in for a role; everybody decides for themselves.
- No payments, subscriptions, revenue or advertising data.
