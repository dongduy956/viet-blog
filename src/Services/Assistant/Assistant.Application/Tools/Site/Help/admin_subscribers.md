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

How an address gets in
- After somebody enters an address on the site, a confirmation mail is sent. The address becomes active only when the link in it is used, so wrong or foreign addresses do not receive newsletters.

Statuses
- "Đang nhận tin" (Active): can be chosen for broadcasts.
- "Đã ngừng nhận" (Stopped): not confirmed yet, or unsubscribed. Kept in the list, but not offered as a recipient.

Actions
- "Ngừng gửi" (Deactivate): one contact at a time, notifications update. Readers can also unsubscribe by themselves with the link at the end of every newsletter or at `/ca-nhan/bao-mat`.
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
- Totals in the page header count the current page only (50 rows). The report `/admin/reports/broadcasts` has the overall figures.
- A stopped address is skipped when a broadcast is sent, even if it was typed by hand. An address that was never in the list does receive the message, so check lists you paste.
