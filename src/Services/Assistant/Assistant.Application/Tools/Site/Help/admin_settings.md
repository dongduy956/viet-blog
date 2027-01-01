---
title_vi: Cài đặt chung
title_en: General settings
url: /admin/settings/general
access: admin
---
Open `/admin/settings/general` "Cài đặt chung" (General settings). Reading needs settings read; "Lưu cài đặt" (Save settings) needs settings update.

Settings on the page
- "Tên trang web" (Site name), `site.name`, up to 150 characters: logo and the texts of the contact, FAQ, terms and privacy pages.
- "Khẩu hiệu" (Tagline), `site.tagline`, up to 300: shown with the logo in the footer.
- "Mô tả website" (Site description), `site.description`, up to 1,000: saved, but not shown on any public page at present. For search engines use the default description below.
- "Email liên hệ quản trị" (Admin contact email), `site.contact_email`: general support address on `/lien-he`, and in the FAQ, terms and privacy pages.
- "Cho phép đăng ký" (Allow registration), `content.registration_enabled`: when off, new sign-ups are refused at `/register` and `/admin/register`. Existing users can sign in, and staff can still create users in `/admin/users`.
- "Tiêu đề mặc định" (Default title), `seo.default_title`, up to 200: browser title.
- "Mô tả mặc định" (Default description), `seo.default_description`, up to 500: description for search engines.

When changes appear
- Most are visible after reloading. The default title and description can take about 5 minutes.

Stored settings without a field on the page
- `site.editorial_email` and `site.security_email`: the editorial and security contacts on `/lien-he`.
- `reader.monthly_goal`: the reading goal shown to readers, 24 by default.
- Ask the technical team to change these.

Not managed here
- E-mail server, Telegram bot, AI assistant limits, storage and upload limits: these belong to the server configuration.
- Logo image, colours, menus, and the texts of the terms or privacy pages: these are part of the application.

Your own name, avatar and bio are at `/admin/settings/profile`.
