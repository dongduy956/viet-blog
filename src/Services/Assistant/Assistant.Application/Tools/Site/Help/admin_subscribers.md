---
title_vi: Người nhận bản tin và Telegram
title_en: Newsletter and Telegram subscribers
url: /admin/newsletter-subscriptions
access: admin
---
Pages
- `/admin/newsletter-subscriptions` "Đăng ký bản tin" (Newsletter): e-mail addresses from the newsletter box on the site.
- `/admin/telegram-subscriptions` "Đăng ký Telegram": people who started the bot, with name, @username, Telegram ID and the linked site account if there is one.
- Both need notifications read.

Statuses
- "Đang nhận tin" (Active): can be chosen for broadcasts.
- "Đã ngừng nhận" (Stopped): kept in the list, but not offered as a recipient.

Actions
- "Ngừng gửi" (Deactivate): one contact at a time, notifications update. Use it when somebody asks to unsubscribe, because readers have no unsubscribe button for e-mail.
- Delete: one or several, notifications delete. It cannot be undone.
- Export: all rows matching the filters, notifications read.
- "Sao chép email trên trang" (Copy emails on this page) copies only the current page.
- "Soạn email" (Compose email) and "Soạn tin Telegram" (Compose Telegram) open the broadcast page.

Not possible here
- Adding a subscriber, importing a list, or turning a stopped contact on again. The person subscribes again on the site, or sends /start to the bot.
- Groups, tags or segments of subscribers.

Good to know
- A Telegram contact stops automatically when the person sends /stop, disconnects the account at `/ca-nhan`, or blocks the bot and a message fails.
- A newsletter address is not connected with a site account, even if the same e-mail is used. One person can be in both lists.
- The newsletter sign-up does not verify the address, so wrong or foreign addresses are possible.
- Totals in the page header count the current page only (50 rows). The report `/admin/reports/broadcasts` has the overall figures.
- A deactivated address typed by hand on the compose page still receives the message. Check lists you paste.
