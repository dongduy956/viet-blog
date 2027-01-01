# Báo cáo quản trị

Mỗi trang trả lời một câu hỏi. Người dùng chỉ thấy trang mình có quyền đọc.

| Trang | Đường dẫn | Quyền đọc | Câu hỏi | API |
| --- | --- | --- | --- | --- |
| Tổng quan | `/admin` | bất kỳ | Có ổn không, cần làm gì? | các API bên dưới |
| Bài viết | `/admin/reports/posts` | `posts` | Đăng bao nhiêu, bài nào được xem nhiều? | `dashboard/content` |
| Bình luận | `/admin/reports/comments` | `comments` | Còn bao nhiêu chờ duyệt, có bị tồn không? | `dashboard/content` |
| Thành viên | `/admin/reports/members` | `users` | Có thêm người mới không, ai giữ vai trò gì? | `dashboard/identity` |
| Gửi tin | `/admin/reports/broadcasts` | `notifications` | Bao nhiêu người nhận, gửi có lỗi không? | `dashboard/notifications`, `dashboard/broadcasts` |
| Thư viện tệp | `/admin/reports/media` | `media` | Tốn bao nhiêu dung lượng? | `dashboard/media` |
| Hệ thống | `/admin/reports/system` | `settings` | Dịch vụ nào lỗi, tác vụ nào hỏng? | `dashboard/system`, `dashboard/transfers` |

API có tiền tố `/api/admin/`. `dashboard/transfers` thuộc Jobs, các API còn lại thuộc Reporting. Độc giả có báo cáo đọc riêng, lấy từ Post.

## Cách tính

- **Ngày** tính theo giờ Việt Nam và gồm cả hôm nay. Xem `ReportPeriod`.
- **So với kỳ trước** là so với số ngày bằng nhau ngay trước đó. Kỳ trước dưới 20 thì hiện số chênh lệch, không hiện phần trăm.
- **Câu kết luận** nằm trong [`libs/adminReports.ts`](../src/Client/libs/adminReports.ts). Muốn đổi khi nào báo "Cần xem" hay "Có lỗi" thì sửa ở đó và test đi kèm.
- **Lượt xem** đếm mỗi lần mở bài, không phải số người.
- **Đang nhận tin** cộng email và Telegram, một người có thể được tính hai lần.
- **Tiếp nhận** là tin đã vào hàng chờ gửi, chưa chắc đã tới người nhận.
- **Đang chạy** ở trang Hệ thống nghĩa là dịch vụ có trả lời trong 3 giây. Database và hàng đợi xem ở Grafana.

Jobs tự xóa đợt gửi tin và tác vụ nhập/xuất đã xong sau `Jobs:CleanupRetentionHours` (mặc định 24 giờ). Vì vậy số liệu về chúng chỉ là gần đây và không so với kỳ trước.

## Xem và xuất dữ liệu

**Xem số liệu từng ngày** dưới biểu đồ mở bảng số của đúng biểu đồ đó. Nút **Tải CSV** lưu số liệu từng ngày của khoảng thời gian đang chọn. Trang Hệ thống không có số liệu theo ngày nên không có nút này.
