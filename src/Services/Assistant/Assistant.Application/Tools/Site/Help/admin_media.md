---
title_vi: Thư viện media
title_en: Media library
url: /admin/media
access: admin
---
Upload (media create)
1. Open `/admin/media` and press "Tải lên tệp mới" (Upload file).
2. Choose one file. Several files at once are not supported.
3. Optionally add alt text (up to 500 characters) and a caption (up to 1,000).
- Types: JPG, PNG, WebP, GIF and PDF. Size: up to 10 MB, images up to 25 megapixels. Empty files are refused.
- Alt text and caption cannot be edited after upload. Upload the file again to change them.

Use a file in a post
- Press "Sao chép URL" (Copy URL) and insert the address in the Markdown content. The image button of the editor does both steps at once.

Find files (media read)
- Search by file name, alt text or caption. Filter by format. Grid or list, 24 per page. "Xem trước" (Preview) opens the file.
- The switch between images and other files only filters the page you are looking at. The format filter searches the whole library.
- "Thiếu Alt text" (Missing Alt text) marks images without a description. The report `/admin/reports/media` shows how many there are.

Delete (media delete)
- One file at a time. The file itself is removed for good. Copies on the image network can stay visible for a few minutes.
- The system does not check whether the file is still used. Posts, avatars, series covers, the site logo, the browser tab icon or the sharing image that use it will break, so check first.

Avatars
- User pictures are limited to 2 MB and JPG, PNG or WebP. Uploading your own avatar does not need a media permission.

Not available
- Folders, cropping or resizing, replacing a file while keeping its address, bulk delete, and import or export.

Common failures
- The file is too large: reduce it to 10 MB or less.
- The file is damaged or has the wrong type: save it again as JPG, PNG, WebP, GIF or PDF.
- File storage is unavailable: wait a little and try again.
- Unsupported type: convert it, for example SVG or MP4 are not accepted.
- No upload button: your role lacks media create.
