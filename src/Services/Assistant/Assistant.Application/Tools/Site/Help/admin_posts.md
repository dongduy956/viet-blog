---
title_vi: Quản lý bài viết
title_en: Manage posts
url: /admin/posts
access: admin
---
Create: press "Viết bài mới" (New Post) or open `/admin/posts/new` (posts create).
- Title (required, up to 255 characters), short summary, Markdown content (required). Everything in the toolbar reaches the readers: headings, text styles, links, images, bullet, numbered and task lists, quotes, tables and code. Mermaid diagrams and KaTeX formulas are not supported; use an image.
- "Đường dẫn bài viết" (slug): filled from the title until you edit it, up to 280 characters, must be unique. "Đường dẫn slug này đã tồn tại." means it is used, possibly by a deleted post.
- One category, several series and tags, and "Bài viết nổi bật" (Featured). The home page shows up to 3 featured posts.
- "Xem trước" (Preview), "Lưu nháp" (Save draft), "Xuất bản" (Publish; needs posts publish).
- "Ảnh bìa" (Cover image): upload a JPG, PNG, WebP or GIF up to 10 MB or choose one from the library. Shown at the top of the article, in lists and when the link is shared.
- "Hiển thị trên Google" (Search appearance): SEO title and description for this post. Empty fields use the title and the summary.
- "Thời điểm đăng" (Publication time): choose a future time and press "Lên lịch đăng" (Schedule). The post is "Đã lên lịch" (Scheduled) and appears by itself at that time. Clear the field to publish at once.

Unsaved text
- The editor keeps a copy in this browser while you type, for 30 days. If the page was closed before saving, open the post again and press "Khôi phục" (Restore) or "Bỏ bản này" (Discard). The copy is not on other devices.

Edit and status (posts update)
- Who may edit: people with posts publish can edit and delete every post. Others with posts update or delete can change only the posts they wrote.
- "Lưu thay đổi" (Save changes) updates a published post.
- "Lịch sử phiên bản" (Version history) keeps the last 50 saved versions. Open one, press "Dùng phiên bản này" (Use this version), check it and save.
- Changing the slug of a post keeps the old address working: it leads to the new one.
- "Về nháp" (Unpublish) hides it from readers and clears the publish date.
- "Lưu trữ bài viết" (Archive) under "Thao tác khác" (More) takes an old post offline but keeps it in the list as "Đã lưu trữ" (Archived). Publish it again whenever you like.
- Publishing, scheduling, archiving, "Về nháp" (Unpublish) and every other change of status also need posts publish. Without it a new post is saved as a draft, and editing a post keeps its status: a published post stays online with the new text.

Not available in the editor
- SEO keywords, changing the author (possible by import), and two people editing the same post at once.

Images
- The editor's image button, pasting and dropping upload the image to the media library and insert its address. Types: JPG, PNG, WebP and GIF, up to 10 MB. This needs the media create permission. Without it, only an image address can be inserted.
- Saving is paused while images upload. Write a description between the square brackets of `![](...)` for readers who cannot see the image.
- Without media create, insert an image by its address, for example with "Sao chép URL" (Copy URL) in `/admin/media`.
- Deleting a file in the library removes the picture from every post that uses it.

Links
- Write `[text](address)`. The address must start with `https://`, `http://`, `mailto:`, `tel:`, `/` or `#`, otherwise readers see plain text. Links to other sites open in a new tab.

List filters
- Search in title, slug, summary, category, tags and series, not in the body. Filter by status, featured, category, tag, series, author (needs users read), created and published date. 20 per page.

Delete (posts delete)
- One or several posts. They move to "Thùng rác" (Trash) `/admin/posts/trash`, where "Khôi phục" (Restore) brings a post back as a draft. Their slugs stay taken. To hide a post temporarily, unpublish or archive it.

Reading time is words divided by 200, rounded up. Changes can take a short time to appear on the public site.
