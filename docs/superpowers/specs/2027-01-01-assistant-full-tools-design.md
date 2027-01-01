# Trợ lý AI trả lời mọi câu hỏi về VietBlog

Trạng thái: đã duyệt ngày 2027-01-01 (phương án B). Nối tiếp [nền tảng tool qua MCP](2026-12-31-ai-assistant-mcp-design.md).

## Mục đích

Khách, độc giả và quản trị viên hỏi bất cứ điều gì về VietBlog thì nhận được câu trả lời dựa trên dữ liệu thật hoặc hướng dẫn đúng với sản phẩm, thay vì "chưa hỗ trợ". Dữ liệu nào chưa có RPC thì viết thêm RPC ở service sở hữu.

## Ngoài phạm vi

- Tool tạo, sửa, xóa. Phần này được yêu cầu và làm sau đó, xem [cách hoạt động](../../feature-workflows.md#tool-tạo-sửa-xóa).
- Ghi thêm loại dữ liệu hệ thống chưa từng lưu, ví dụ nhật ký thao tác. Trợ lý nói rõ hệ thống không lưu gì và cách gần nhất để biết.

## Điều phải tránh

- Gửi email, tài khoản Telegram, địa chỉ người nhận tới nhà cung cấp AI. Chữ tự do (bình luận, phản hồi) được che email và số điện thoại. Email của chính người hỏi được rút gọn dạng `d***@example.com`.
- Người thiếu quyền thấy hoặc gọi được tool quản trị. Nội dung bài nháp không được gửi đi, chỉ tiêu đề, tóm tắt và trạng thái.
- Trả lời "không có" khi thật ra thiếu quyền hoặc service lỗi.

## Các cách đã cân nhắc

| Cách | Được | Mất |
| --- | --- | --- |
| **B. Có dữ liệu quản trị, che dữ liệu cá nhân (đã chọn)** | Trả lời được cả số liệu quản trị, dùng được AI hiện tại | Muốn xem email thì phải mở trang quản lý |
| A. Chỉ độc giả | Ít rủi ro nhất | Admin không hỏi được gì |
| C. Đầy đủ dữ liệu | Không giới hạn | Phải dùng AI trả phí hoặc tự chạy |

Với câu hỏi số liệu, một RPC phân tích linh hoạt (chỉ số × cách nhóm × khoảng ngày × bộ lọc) trong Reporting được chọn thay cho mỗi câu một RPC, vì Reporting đã có bản chiếu của mọi service.

## Tool

Quyền: **K** khách, **Đ** đã đăng nhập, `module:bit` theo quyền, **Q** bất kỳ quyền quản trị nào.

| Tool | Quyền | Nguồn |
| --- | --- | --- |
| `posts_most_viewed`, `posts_latest` | K | Có sẵn |
| `posts_search` | K | Mở rộng: lọc danh mục, tag, series, tác giả, thời gian đọc, ngày đăng, nổi bật, sắp xếp |
| `posts_most_discussed` | K | `ListMostViewedPosts` thêm `metric` = `comments`, `saves` |
| `posts_detail` | K | `GetPublicPost`, trích nội dung |
| `posts_comments` | K | `ListComments` |
| `topics_list` | K | `GetContentOverview`, `GetSeriesCatalog` |
| `authors_list`, `authors_detail` | K | `GetContentOverview`, `ListPublicUsers`, `ListPublicPosts` |
| `site_statistics`, `site_info`, `site_help` | K | `GetContentOverview`, `ListPublicSettings`, bài hướng dẫn |
| `my_profile` | Đ | `GetCurrentUser`, `GetPublicUser`, quyền trong token |
| `my_library` | Đ | `ListSavedPosts`, `ListReadingHistory`, `GetReaderDashboard` |
| `my_reading_stats` | Đ | `GetReaderDashboard` |
| `my_follows` | Đ | `ListFollowingUsers`, **RPC mới** `ListFollowers` |
| `my_comments` | Đ | **RPC mới** `ListMyComments` |
| `my_posts` | Đ | `ListPublicPosts`, `ListPosts` nếu có quyền |
| `my_subscriptions` | Đ | `GetTelegramAccount`, **RPC mới** `GetMyNewsletterSubscription` |
| `admin_report` | Q, kiểm tra theo chỉ số | **RPC mới** `GetMetricReport` ở Reporting |
| `admin_dashboard` | Q, kiểm tra theo mảng | 5 dashboard của Reporting |
| `admin_readers` | `posts:1` | **RPC mới** `GetReadingReport` ở Post |
| `admin_posts` | `posts:1` | `ListPosts` |
| `admin_comments` | `comments:1` | `ListAdminComments` |
| `admin_taxonomy` | Q, kiểm tra theo loại | catalog danh mục, tag, series |
| `admin_users`, `admin_user_detail` | `users:1` | `GetUsers`, `GetUser` (thêm lần đăng nhập cuối, xác nhận email) |
| `admin_roles` | `roles:1` | `GetRoles`, `GetModulePermissions` |
| `admin_media` | `media:1` | `GetFilesCatalog` thêm `sort_by=size` |
| `admin_subscribers` | `notifications:1` | danh sách đăng ký, không kèm danh tính |
| `admin_broadcasts`, `admin_broadcast_detail` | `notifications:1` | `ListBroadcasts`, `GetBroadcast`, `GetBroadcastTracking` |
| `admin_jobs` | Q | `ListTransferJobs` (job của chính người hỏi) |
| `admin_settings` | `settings:1` | `GetSettings` |
| `admin_system_health` | `settings:1` | gRPC health của từng service |
| `admin_help` | Q | bài hướng dẫn quản trị |

## Các sửa đổi khác

- **Lỗ hổng quyền bình luận:** thêm 5 RPC quản trị bình luận vào `GrpcAuthorizationPolicy` với đúng bit của route Gateway.
- **Token hết hạn:** Client làm mới token trước khi hỏi. Không làm mới được thì gửi như khách.
- **Chat ở `/admin`:** hiện ở mọi trang quản trị trừ đăng nhập, đăng ký, quên mật khẩu. Câu gợi ý theo vai trò.
- **Hướng dẫn hệ thống:** nói đúng phạm vi mới, biết người hỏi đã đăng nhập hay chưa, mời đăng nhập hoặc nói cần quyền gì khi thiếu tool.
- **Số lượt gọi AI mỗi câu:** tăng từ 4 lên 6 vì câu quản trị hay cần tra hai bước.

## Kiểm thử và nghiệm thu

- Mỗi RPC mới có test trên Postgres thật. Mỗi tool có test qua `/mcp`, gồm trường hợp thiếu quyền, và ít nhất 4 câu hỏi mẫu.
- Một test quét toàn bộ kết quả tool với dữ liệu giả có email, số điện thoại, tài khoản Telegram để chắc không lọt ra ngoài.
- Chạy bộ câu hỏi mẫu với AI thật, đạt ít nhất 90%. Nếu không đạt thì thêm bước lọc tool theo nhóm.
