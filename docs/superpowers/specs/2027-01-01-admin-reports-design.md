# Tách báo cáo quản trị thành từng trang

Trạng thái: đã duyệt ngày 2027-01-01.

## Mục đích

Admin mở trang quản trị là biết hệ thống đang chạy ra sao và cần làm gì. Trang Tổng quan cũ hiện 17 khối cùng lúc, nhiều khối trùng nhau.

## Các cách đã cân nhắc

| Cách | Được | Mất |
| --- | --- | --- |
| **Mỗi báo cáo một trang trong menu "Báo cáo" (đã chọn)** | Mỗi trang trả lời đúng một câu hỏi, có link riêng, phân quyền theo trang | Thêm 6 mục menu |
| Thêm tab trong trang Tổng quan | Ít thay đổi menu | Trang cũ đã có 3 tab mà vẫn rối |

## Các trang

| Trang | Đường dẫn | Quyền đọc | Câu hỏi |
| --- | --- | --- | --- |
| Tổng quan | `/admin` | bất kỳ | Hôm nay có ổn không, cần xử lý gì? |
| Bài viết | `/admin/reports/posts` | `posts` | Đăng bao nhiêu, bài nào được xem nhiều? |
| Bình luận | `/admin/reports/comments` | `comments` | Còn bao nhiêu chờ duyệt, có bị tồn không? |
| Thành viên | `/admin/reports/members` | `users` | Có thêm người mới không, ai giữ vai trò gì? |
| Gửi tin | `/admin/reports/broadcasts` | `notifications` | Bao nhiêu người nhận, gửi có lỗi không? |
| Thư viện tệp | `/admin/reports/media` | `media` | Tốn bao nhiêu dung lượng? |
| Hệ thống | `/admin/reports/system` | `settings` | Dịch vụ nào lỗi, tác vụ nào hỏng? |

- Mỗi báo cáo gồm một câu kết luận, tối đa 4 con số, một biểu đồ, một bảng chi tiết và nút tải CSV.
- Tổng quan gồm danh sách việc cần xử lý, 4 con số và một dòng kết luận cho mỗi báo cáo.
- Khi còn phần chưa tải được, Tổng quan không được nói "mọi thứ đang ổn".
- Ngày tính theo giờ Việt Nam, giống trợ lý AI.

## API thêm

- So với kỳ trước cho thành viên, thư viện tệp và đăng ký nhận tin.
- Tình trạng 7 dịch vụ: `GET /api/admin/dashboard/system`, service Reporting.
- Tác vụ nhập/xuất của toàn hệ thống: `GET /api/admin/dashboard/transfers`, service Jobs. Chỉ trả số lượng, loại dữ liệu và lỗi. Không trả tên tệp hay người tạo.

## Giới hạn

Jobs tự xóa tác vụ và đợt gửi tin đã xong sau 24 giờ. Vì vậy trang Hệ thống và phần đợt gửi của trang Gửi tin chỉ nói về dữ liệu gần đây, không so với kỳ trước, và ghi rõ điều này trên trang. Trang Hệ thống không có biểu đồ hay CSV vì không có dữ liệu theo ngày.

## Ngoài phạm vi

- Đổi thời gian lưu tác vụ và đợt gửi tin.
- Kiểm tra riêng database, hàng đợi, tìm kiếm. Việc này có Grafana.
- Dashboard cá nhân của độc giả.

## Bỏ đi

Khối lối tắt (trùng menu), khối tình trạng tải số liệu, các bảng xếp hạng theo tổng mọi thời gian, số lượng thẻ và chuỗi bài, biểu đồ "đăng nhập lần cuối" (mỗi người chỉ được đếm ở lần đăng nhập gần nhất nên nhìn dễ hiểu nhầm).
