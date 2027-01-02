---
title_vi: Tìm kiếm và duyệt bài
title_en: Search and browse
url: /tim-kiem
access: public
---
Search page `/tim-kiem`
- Looks in the title, slug, summary and tag names. It does not look inside the article body, and it does not match author or category names. Use the filters or `/authors` for those.
- Filters: "Danh mục" (categories, several allowed), "Thời gian đăng" (24 hours, 7 days, 30 days, this year since 1 January), "Thời lượng đọc" (under 5, 5 to 10, over 10 minutes), "Thẻ phổ biến" (the 12 most used tags, several allowed).
- Sort: "Liên quan nhất" (Relevance), the default, "Mới nhất" (Newest), "Xem nhiều nhất" (Most viewed). At present "Liên quan nhất" lists matching articles from newest to oldest, the same order as "Mới nhất".
- "Đặt lại" (Reset) clears filters. Results can be shown as a list or a grid. The last 6 searches are remembered in this browser only.

Quick search
- The search box in the header opens with Ctrl+K or Cmd+K. It needs at least 2 characters and shows 5 results.

Browse
- `/posts`: all published articles, by category, newest or most viewed.
- `/categories`: all categories, with a search box that ignores accents; sort by newest or most read. Each category has its own page `/categories/<slug>`.
- `/authors`: authors with at least one published article. Search by name or @username, filter by category, sort by number of articles or views. An author page has the tabs "Bài viết" (Articles), "Chủ đề" (Topics) and "Giới thiệu" (About).
- Tags: clicking a tag opens the search page filtered by it.
- `/series` "Chuỗi bài" (Series): articles that belong together, numbered in reading order. Each series has its own page `/series/<slug>`.
- RSS: `/rss.xml` has the 30 newest articles for feed readers.

If nothing is found
- Use fewer or shorter words and remove filters.
- Only published articles appear. A newly published or edited article can take a short while to reach search.
