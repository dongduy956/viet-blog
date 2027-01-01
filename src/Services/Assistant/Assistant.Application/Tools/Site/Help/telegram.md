---
title_vi: Kết nối Telegram
title_en: Connect Telegram
url: /ca-nhan
access: public
---
Connect your account
1. Sign in and open `/ca-nhan`. Find the card "Kết nối với bot Telegram" (Connect Telegram bot).
2. Press "Tạo liên kết Bot" (Create bot link).
3. Press "Mở ứng dụng Telegram" (Open Telegram) and then Start in the chat with the bot.
4. The page checks every 3 seconds and shows the connection when it succeeds.
- The link is valid for 15 minutes and works once. Creating a new link cancels the previous one.
- Each account has one Telegram connection. Linking another Telegram account replaces the old link. The old Telegram account may still get messages until it sends /stop.

Disconnect
- Press "Ngắt kết nối" (Disconnect) on the same card. You also stop receiving messages. Sending /stop to the bot or blocking it stops them too.

Bot commands (private chat only)
- /start: receive messages. This also works without a site account.
- /stop: stop receiving messages.
- /help: list the commands.

What you receive
- Messages that the editorial team sends to Telegram subscribers. Publishing a new article does not send a message automatically, even though the card mentions new-article notices.
- To answer a message, use Reply on that exact message; the team can then read it in the campaign report. Other messages to the bot are not treated as feedback. The bot is not a support chat; for help use `/lien-he`.

If it does not work
- The link expired or was already used: create a new one.
- The site reports that the Telegram bot is not configured: the feature is switched off on this installation. Tell support.
- Nothing arrives: make sure the bot is not blocked and send /start again.
