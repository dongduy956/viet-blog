---
title_vi: Chuyên mục, thẻ và chuỗi bài
title_en: Categories, tags and series
url: /admin/categories
access: admin
---
Pages: `/admin/categories` "Chuyên mục" (Categories), `/admin/tags` "Thẻ từ khóa" (Tags), `/admin/series` "Chuỗi bài viết" (Series). Each has its own permission module with read, create, update and delete.

Create
- Press "Thêm chuyên mục", "Thêm thẻ" or "Tạo chuỗi bài".
- Name and slug are required. The slug is filled from the name and must be unique. Category names must be unique as well.
- Description is optional.
- Categories also have "Chuyên mục cha" (Parent category) and "Thứ tự hiển thị" (Sort order); a higher number comes first. A category cannot be its own parent or sit below its own child.
- Series also have "Ảnh bìa" (Cover), chosen from the media library; this needs media read.
- New items are always active.

Edit
- The switch "Đang hoạt động" (Active) appears only when editing. Inactive categories and tags are hidden from the public lists.
- Clearing a description does not remove the old one. Replace it with new text instead.

Assign to posts
- Choose one category, and any number of tags and series, in the post editor.
- There is no bulk assignment in the post list. For many posts, use the posts import with `category_slug`, `tag_slugs` and `series_slugs`. Import adds tags and series but never removes them.

Delete
- Needs the delete permission, one or several at a time. The admin area has no restore.
- Posts are not deleted; they lose that category, tag or series. Child categories are not deleted.
- To keep the item but hide it, make it inactive.

Public visibility
- Categories: `/categories` and `/categories/<slug>`. Tags: the search page `/tim-kiem`.
- Series: `/series` in the menu "Chuỗi bài" and `/series/<slug>`, where the published posts are numbered from the oldest to the newest. Inactive series are hidden.

Search covers name, slug and description, with a status filter. Lists can be exported and imported.
