---
title_vi: Quản lý bài viết
title_en: Manage posts
url: /admin/posts
access: admin
---
Create: press "Viết bài mới" (New Post) or open `/admin/posts/new` (posts create).
- Title (required, up to 255 characters), short summary, Markdown content (required; tables, Mermaid and KaTeX work).
- "Đường dẫn bài viết" (slug): filled from the title until you edit it, up to 280 characters, must be unique. "Đường dẫn slug này đã tồn tại." means it is used, possibly by a deleted post.
- One category, several series and tags, and "Bài viết nổi bật" (Featured). The home page shows up to 3 featured posts.
- "Xem trước" (Preview), "Lưu nháp" (Save draft), "Xuất bản" (Publish; needs posts publish). There is no autosave.

Edit and status (posts update)
- "Lưu thay đổi" (Save changes) updates a published post.
- "Về nháp" (Unpublish) hides it from readers and clears the publish date.
- Status "archived" can be set only by import. There is no archive button, and the list shows archived posts as drafts.
- There is no scheduled publishing: save a draft and publish it by hand.
- Publishing, "Về nháp" (Unpublish) and every other change of status also need posts publish. Without it a new post is saved as a draft, and editing a post keeps its status: a published post stays online with the new text.

Not available in the editor
- Cover image, SEO title, description or keywords, changing the author (possible by import), and older versions of a post.

Images
- Images inserted with the editor's upload button are stored inside the content and make it heavy. Prefer uploading in `/admin/media`, then use "Sao chép URL" (Copy URL).

List filters
- Search in title, slug, summary, category, tags and series, not in the body. Filter by status, featured, category, tag, series, author (needs users read), created and published date. 20 per page.

Delete (posts delete)
- One or several posts. The admin area cannot restore them, and their slugs stay taken. To hide a post temporarily, unpublish it.

Reading time is words divided by 200, rounded up. Changes can take a short time to appear on the public site.
