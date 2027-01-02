---
title_vi: Link rút gọn
title_en: Short links
url: /admin/short-links
access: admin
---
Short links look like `/s/<name>` on this website. They lead to a published post, an author or any public web address.

In the assistant
- Ask to shorten a web address, post or author. Specify an optional code, expiry date, tracking labels, note or password protection. Review the destination and press Confirm. The saved link has copy and QR actions.
- A generated password appears once. Never send a password to the chat. For a specific password use the form on the short links page.
- Give an exact code or link to edit it, turn it on or off, replace or remove its password, or view its statistics. A deletion card accepts up to 20 codes. Check each code before confirming.
- Ask for a CSV or Excel export with the same filters as the list. The file appears in notifications.

Reports
- Open `/admin/reports/short-links` with short_links read permission. Compare opens and new links with the previous period, download daily CSV or review top links, sources, devices, destination types and UTM campaigns.
- Ask for totals or breakdowns by date range in Vietnam time. Counts exclude deleted links. Campaign, password, status, origin and destination type use current settings. Reports can lag for a few seconds.

Create a link, button "Tạo link" (Create link), needs short_links create
1. Choose "Bài viết" (Post), "Tác giả" (Author) or "Địa chỉ web" (Web address), then the target.
2. "Tên link" (Link name) is optional: 3 to 50 letters without accents, digits or hyphens. Empty gives a random code of 7 characters. The name cannot be changed later and cannot be used again after the link is deleted.
3. Optional: "Ghi chú" (Note), "Mật khẩu" (Password), "Ngày hết hạn" (Expiry date), "Nhãn theo dõi (UTM)" (Tracking labels), and "Bật link" (Link is on).
4. The next window has "Sao chép link" (Copy link) and "Tải ảnh PNG" (Download PNG) for the QR code.

Password
- Optional for each link, 6 to 100 characters. Nobody can see it again after saving, so keep a copy. When editing, choose "Giữ nguyên" (Keep), "Đổi mật khẩu" (Change) or "Bỏ mật khẩu" (Remove).
- Visitors type it before they go on. They do not see where the link leads. After 20 wrong attempts within 15 minutes the link accepts no password until those 15 minutes are over.

Edit, turn off, delete
- The pencil edits a link, including its target. People who open the link then go to the new target. "Tắt link" (Turn off) pauses it. Both need short_links update.
- Deleting is permanent and needs short_links delete. Tick rows to delete several.
- Links marked "Tạo bởi nút chia sẻ" (Created by the share button) are made when a reader presses share on a post or an author page. Only their note and on/off state can be changed. After deleting one, the next share creates a new link.

Statistics
- Press the link, or "Xem số liệu" (View statistics) in the menu of a row: opens in the last 7, 30 or 90 days, per day, by source (Facebook, Zalo, Google, direct and so on) and by device.
- These are opens, not people. Bots and link previews are not counted. Days follow Vietnam time. Opens of a link with a password count after the right password.

Find and export
- Updates can take a few seconds to appear in searches, filtered lists and filtered exports. Clear the filters to see a newly saved link right away. For a search longer than 200 characters, paste the full value.
- Search by name, note, campaign or target: the title or address of a post, the name or page of an author, or a web address. A pasted short link works too. Filter by status, target, password and origin; sort by newest or most opened. "Xuất" (Export) gives the filtered list as Excel or CSV. Passwords are never exported.

What visitors see when a link does not open
- "Không tìm thấy link": wrong name or deleted. "Link đã tạm dừng": turned off. "Link đã hết hạn": expired. "Nội dung không còn": the post is no longer published or was deleted. An author link always opens the author page.
