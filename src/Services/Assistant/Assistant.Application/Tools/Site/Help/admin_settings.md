---
title_vi: Cài đặt chung
title_en: General settings
url: /admin/settings/general
access: admin
---
Open `/admin/settings/general` "Cài đặt chung" (General settings). Reading needs settings read; saving needs settings update. After a change a bar appears at the bottom with the number of unsaved changes: "Lưu cài đặt" (Save settings) saves all of them, "Bỏ thay đổi" (Discard changes) undoes them.

Name and logo
- "Tên trang web" (Site name), `site.name`, required, up to 150 characters: shown with the logo, in page titles, in the admin area, in e-mails and in the texts of the contact, FAQ, terms and privacy pages.
- "Khẩu hiệu" (Tagline), `site.tagline`, up to 300: next to the logo.
- "Mô tả website" (Website description), `site.description`, up to 1,000: in the footer.
- "Logo", `site.logo_url`, and "Biểu tượng trên tab trình duyệt" (Browser tab icon), `site.favicon_url`: upload an image (PNG, JPG, WebP or GIF, up to 10 MB and 25 megapixels) or paste an address. Empty means the leaf logo and the built-in icon. Uploading needs media create.

Contact
- "Email liên hệ quản trị" (Admin contact email), `site.contact_email`, required: general support address on `/lien-he`, and in the FAQ, terms and privacy pages.
- "Email ban biên tập" (Editorial email), `site.editorial_email`, and "Email báo lỗi bảo mật" (Security email), `site.security_email`: on `/lien-he`. Empty means the admin contact email is used.

Social networks
- `social.facebook_url`, `social.instagram_url`, `social.youtube_url`, `social.tiktok_url`, `social.linkedin_url`: full addresses starting with https://. Each one that is filled in gets an icon in the footer; empty ones are hidden.

Members and comments
- "Cho phép đăng ký" (Allow registration), `content.registration_enabled`: when off, the sign-up buttons are hidden and new sign-ups are refused. Existing users can sign in, and staff can still create users in `/admin/users`.
- "Cho phép bình luận" (Allow comments), `content.comments_enabled`: when off, nobody can add a comment. Existing comments stay visible.
- "Duyệt bình luận trước khi hiện" (Approve comments first), `content.comments_require_approval`: new and edited comments wait as pending in `/admin/comments`. Comments by people with comments update appear at once.
- "Mục tiêu đọc mỗi tháng" (Monthly reading goal), `reader.monthly_goal`, 1 to 1,000: the progress ring at `/bai-viet-cua-toi`.

Search and sharing
- "Tiêu đề mặc định" (Default title), `seo.default_title`, up to 200: browser title of the home page. Empty means the site name.
- "Mô tả mặc định" (Default description), `seo.default_description`, up to 500: description for search engines. Empty means the website description. Posts, categories, authors and series have their own titles and descriptions.
- "Ảnh khi chia sẻ" (Sharing image), `seo.share_image_url`: picture shown when a link to the site is shared.
- "Cho công cụ tìm kiếm lập chỉ mục" (Let search engines index the site), `seo.indexing_enabled`: when off, pages ask search engines not to list them. Pages already listed can take days or weeks to disappear.

When changes appear
- On the site: after reloading the page. Comment rules and the name in e-mails: within about 30 seconds.

The bottom of the page shows when the settings were last changed and by whom. There is no history of older values.

Not managed here
- E-mail server, Telegram bot, Google sign-in, the public site address, AI assistant limits, storage and upload limits: these belong to the server configuration.
- Colours, menus, and the texts of the terms or privacy pages: these are part of the application.

Your own name, avatar and bio are at `/admin/settings/profile`.
