# Bổ sung các tính năng còn thiếu

Ngày 02/01/2027. Người dùng đã duyệt danh sách phạm vi trong hội thoại ("làm hết những gì bạn liệt kê"). Các mục ghi **Mặc định** là lựa chọn của người viết code, có thể đổi.

## Mục tiêu

Lấp các chỗ hở đã liệt kê: SEO, bản tin, quyền theo tác giả, bảo mật tài khoản, tương tác của độc giả, quy trình biên tập và vận hành. Không làm: thanh toán, quảng cáo, tin nhắn riêng, gửi email cho từng thông báo.

## Cách làm chung

- Mở rộng đúng service đang sở hữu dữ liệu, không thêm service mới. Phương án tách service "Engagement" bị loại vì bình luận và bài viết cùng giao dịch.
- Mỗi service giữ một migration `InitialCreate`, tạo lại tại chỗ. SQL nằm trong `_init_db.sh`, ở các đoạn đánh dấu `Reader features`, chạy lại được trên DB đang có.
- Đổi tính năng người dùng thấy thì sửa bài tương ứng trong `Tools/Site/Help` của trợ lý.

## Các đợt

### 1. Post

| Mục | Thiết kế |
| --- | --- |
| Quyền theo tác giả | **Mặc định:** người có quyền xuất bản (`posts:16`) sửa và xóa mọi bài. Người khác chỉ sửa, xóa bài của mình. Nhập file theo cùng luật. |
| Ảnh bìa, SEO | Thêm `cover_media_id`, `seo_title`, `seo_description` vào tạo, sửa và chi tiết bài. |
| Hẹn giờ | Bài `published` có `published_at` ở tương lai. Bộ lọc công khai đã ẩn sẵn. |
| Phiên bản | Mỗi lần đổi tiêu đề, tóm tắt hoặc nội dung thì lưu bản cũ vào `post_revisions`, giữ 50 bản gần nhất. Khôi phục bằng cách nạp bản cũ vào trình soạn thảo rồi lưu. |
| Thùng rác | Liệt kê và khôi phục bài đã xóa. |
| Đổi đường dẫn | Bảng `post_slug_redirects`. Đường dẫn cũ trả về bài hiện tại, Client chuyển hướng vĩnh viễn. |
| Bình luận | Trả lời một cấp, sửa và xóa của chính mình, thích, báo cáo. Cài đặt `content.comments_require_approval` bật duyệt trước, mặc định tắt. |
| Series | Tra theo slug, trang `/series` và `/series/{slug}`. |

### 2. Auth

| Mục | Thiết kế |
| --- | --- |
| Dò mật khẩu | Sai 10 lần trong 15 phút thì tạm khóa đăng nhập của tài khoản đó 15 phút. Đặt lại mật khẩu thì mở khóa. |
| Đổi mật khẩu | Cần mật khẩu hiện tại, kết thúc các phiên khác. |
| Xóa tài khoản | Cần mật khẩu. Ẩn danh hóa hồ sơ, bình luận; xóa bài đã lưu, lịch sử đọc, thông báo, Telegram. Bài đã viết được giữ. Không cho xóa người quản trị toàn quyền cuối cùng. |
| Xác minh email | Gửi liên kết sau đăng ký, có nút gửi lại. **Mặc định:** không chặn đăng nhập khi chưa xác minh. |
| Google | Chỉ hiện khi có `GOOGLE_CLIENT_ID`. Nếu email trùng tài khoản chưa xác minh thì đổi mật khẩu cũ thành ngẫu nhiên trước khi liên kết, để người chiếm trước email không giữ được quyền vào. |
| Hai lớp | TOTP cùng mã khôi phục dùng một lần. Áp dụng cho cả mật khẩu, OTP và Google. |
| Nhật ký | Mọi RPC quản trị làm thay đổi dữ liệu được ghi vào `audit_logs`, xem tại `/admin/audit-logs`. |

### 3. Notification và Jobs

| Mục | Thiết kế |
| --- | --- |
| Bản tin | Đăng ký phải bấm liên kết xác nhận. Mỗi email broadcast có liên kết hủy và header `List-Unsubscribe`. Người đã hủy bị bỏ qua khi gửi. |
| Thông báo | Bảng `user_notifications`. Loại: trả lời bình luận, bình luận vào bài của mình, tác giả theo dõi có bài mới. Chuông hiện số chưa đọc. |
| Hủy broadcast | Chỉ khi còn chờ gửi. |

### 4. Client và vận hành

- Trang bài viết, chủ đề, tác giả, series có tiêu đề, mô tả, Open Graph, canonical riêng; bài viết có nội dung trong HTML trả về và JSON-LD. Thêm `sitemap.xml`, `robots.txt`, `rss.xml`.
- Trình soạn thảo: ảnh bìa, SEO, hẹn giờ, lưu trữ, phiên bản, tự lưu bản nháp trong trình duyệt.
- `scripts/backup-postgres.sh`, `scripts/restore-postgres.sh` và hướng dẫn trong `DEPLOYMENT.md`.

## Mặc định đã chọn khi làm

| Chỗ | Cách chạy hiện tại |
| --- | --- |
| Bài viết | Giữ 50 phiên bản. Khôi phục từ thùng rác thành bản nháp. Bài nhập từ file không báo cho người theo dõi. |
| Bình luận | Báo cáo tối đa 500 ký tự. Khi bật duyệt trước, sửa bình luận thì phải duyệt lại, còn người có `comments:4` không phải chờ. Quyết định của người duyệt đóng các báo cáo. |
| Xác thực hai bước | Sai 10 mã thì chờ tối đa 15 phút. Mỗi mã chỉ dùng một lần. Có 10 mã khôi phục. Mất cả hai thì người vận hành xóa dòng trong `user_two_factor`. |
| Giới hạn thử | Đếm bằng Redis. Khi Redis hỏng thì vẫn cho đăng nhập. |
| Xác nhận email | Liên kết dùng được 3 ngày và dùng lại được, vì phần mềm thư hay mở trước liên kết. Gửi lại tối đa 3 lần mỗi giờ. Đổi email thì phải xác nhận lại. |
| Xóa tài khoản | Ảnh đại diện đã tải lên chưa bị xóa khỏi kho tệp. |
| Nhật ký | Module quyền `audit_logs`, chỉ có quyền đọc. Chưa có việc dọn bản ghi cũ. |
| Bản tin | Liên kết trong email chỉ có tác dụng sau khi người đọc bấm nút trên trang. Hủy một chạm của phần mềm thư đi qua `POST /api/newsletter/unsubscribe`. |
| Thông báo | Giữ 180 ngày. Chuông cập nhật mỗi 60 giây. |
| Bản tạm khi soạn bài | Nằm trong trình duyệt, lưu sau 1,5 giây, giữ 30 ngày. |
| SEO | Bài viết luôn lấy mới. Tác giả, ảnh, chủ đề nhớ 5 phút, chuỗi bài 1 phút, sitemap 1 giờ với tối đa 5.000 bài. RSS có 30 bài mới nhất. |
| Cấu hình | `SITE_URL` cho mọi liên kết tuyệt đối, `GOOGLE_CLIENT_ID` để bật Google. |

## Nghiệm thu

Test theo từng mục ở service và Client, build, lint, kiểm tra kiểu. Chạy thử qua trình duyệt những luồng chính.
