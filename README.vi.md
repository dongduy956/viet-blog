# VietBlog

[English](README.md) · **Tiếng Việt**

VietBlog là một trang blog hoàn chỉnh. Độc giả đọc và lưu bài, biên tập viên viết bài, quản trị viên xem số liệu và gửi bản tin. Trang có giao diện tiếng Việt và tiếng Anh, kèm trợ lý AI.

![Trang chủ](docs/images/vi/home.webp)

[Chức năng](#chức-năng) · [Cách chạy](#cách-chạy) · [Cách dùng](#cách-dùng) · [Hệ thống gồm những gì](#hệ-thống-gồm-những-gì) · [Khi gặp lỗi](#khi-gặp-lỗi)

## Chức năng

### Độc giả

- Đọc bài theo danh mục, tác giả, thẻ hoặc chuỗi bài, tìm kiếm có bộ lọc.
- Lưu bài, xem lịch sử đọc, đọc tiếp bài đang dở.
- Bình luận, trả lời, thích và báo cáo bình luận. Theo dõi tác giả và nhận thông báo ở chuông khi có bài mới hoặc có người trả lời.
- Nhận bản tin qua email hoặc Telegram, tự ngừng nhận bất cứ lúc nào.
- Đăng nhập bằng mật khẩu hoặc Google, bật xác thực hai bước, tự đổi mật khẩu và xóa tài khoản.
- Đổi ngôn ngữ Việt/Anh và giao diện sáng/tối ở góc trên bên phải.

| Đọc bài | Tìm kiếm |
| --- | --- |
| ![Trang đọc bài](docs/images/vi/article.webp) | ![Trang tìm kiếm](docs/images/vi/search.webp) |

### Biên tập viên và quản trị viên

- Xem việc cần xử lý ở trang tổng quan, rồi mở báo cáo về bài viết, bình luận, thành viên, gửi tin, thư viện tệp hoặc hệ thống.
- Viết bài bằng Markdown với ảnh bìa và thông tin cho công cụ tìm kiếm. Lưu nháp, xuất bản, hẹn giờ đăng, xem phiên bản cũ, khôi phục bài đã xóa.
- Kiểm duyệt bình luận và các báo cáo của độc giả, quản lý danh mục, thẻ, chuỗi bài và thư viện ảnh.
- Gửi tin qua email hoặc Telegram, gửi ngay hoặc hẹn giờ, rồi xem hiệu quả.
- Tạo link rút gọn như `/s/khuyen-mai-he`, kèm mã QR, có thể đặt mật khẩu hoặc ngày hết hạn, rồi xem số lượt mở.
- Quản lý người dùng, phân quyền theo vai trò và xem nhật ký ai đã thay đổi gì.
- Nhập và xuất dữ liệu bằng Excel hoặc CSV.

| Tổng quan | Quản lý bài viết |
| --- | --- |
| ![Trang tổng quan](docs/images/vi/dashboard.webp) | ![Danh sách bài viết](docs/images/vi/posts.webp) |
| **Viết bài** | **Phân quyền** |
| ![Màn hình viết bài](docs/images/vi/editor.webp) | ![Màn hình phân quyền](docs/images/vi/permissions.webp) |
| **Link rút gọn** | **Số liệu link** |
| ![Danh sách link rút gọn](docs/images/vi/short-links.webp) | ![Số liệu của một link rút gọn](docs/images/vi/short-link-stats.webp) |

### Trợ lý AI

Bấm nút tròn ở góc phải dưới để hỏi về bài viết, cách dùng trang hoặc số liệu. Trợ lý cũng làm giúp được các việc như lưu bài, duyệt bình luận. Mọi thay đổi chỉ được thực hiện sau khi bạn bấm **Xác nhận**.

![Trợ lý AI](docs/images/vi/assistant.webp)

## Cách chạy

### Cần cài trước

- [Docker Desktop](https://www.docker.com/products/docker-desktop/), cấp cho Docker khoảng 10 GB RAM
- [Bun](https://bun.sh)
- Trên Windows: [Git](https://git-scm.com), rồi chạy các lệnh bên dưới trong **Git Bash**

### Bước 1. Tạo file cấu hình

Chạy một lần tại thư mục gốc của dự án. Lệnh này **ghi đè** file `.env` nếu đã có, nên hãy sao lưu trước.

```bash
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out jwt.pem 2>/dev/null

cat > .env <<EOF
POSTGRES_PASSWORD=$(openssl rand -hex 16)
EXPORT_SERVICE_KEY=$(openssl rand -hex 32)
MEDIA_UPLOAD_SERVICE_KEY=$(openssl rand -hex 32)
JWT_PRIVATE_KEY="$(cat jwt.pem)"
JWT_PUBLIC_KEY="$(openssl pkey -in jwt.pem -pubout)"
SMTP_USERNAME=demo@example.com
SMTP_PASSWORD=unused
TELEGRAM_BOT_TOKEN=unused
TELEGRAM_POLLING_ENABLED=false
TELEGRAM_WEBHOOK_SECRET_TOKEN=$(openssl rand -hex 16)
AI_API_KEY=
EOF

rm jwt.pem
```

Trang chạy được ngay với cấu hình này. Bốn tính năng sau cần thông tin thật trong `.env`:

| Muốn dùng | Điền vào |
| --- | --- |
| CDN ảnh | `CLOUDINARY_CLOUD_NAME`, `CLOUDINARY_API_KEY`, `CLOUDINARY_API_SECRET`, lấy miễn phí tại [Cloudinary](https://cloudinary.com). Không điền thì ảnh nằm trong Docker volume |
| Gửi email, gồm cả xác nhận bản tin | `SMTP_USERNAME`, `SMTP_PASSWORD` (Gmail và mật khẩu ứng dụng) |
| Bot Telegram | `TELEGRAM_BOT_TOKEN`, `TELEGRAM_BOT_USERNAME`, và đổi `TELEGRAM_POLLING_ENABLED=true` |
| Trợ lý AI | `AI_API_KEY`, lấy miễn phí tại [Google AI Studio](https://aistudio.google.com/apikey) |
| Đăng nhập bằng Google | `GOOGLE_CLIENT_ID`, xem [cách tạo](DEPLOYMENT.md#google-sign-in) |

### Bước 2. Chạy máy chủ

```bash
docker compose up -d --build gateway jobs-service assistant-service cdc-init
```

Lần đầu khá lâu vì phải tải và build, các lần sau nhanh hơn. Sau khi sửa `.env`, chạy lại đúng lệnh này.

### Bước 3. Chạy trang web

```bash
cd src/Client
bun install --frozen-lockfile
bun run dev
```

Mở **http://localhost:3000**. Trang có sẵn bài viết, tác giả và bình luận mẫu.

### Bước 4. Tạo tài khoản quản trị

1. Đăng ký tài khoản tại http://localhost:3000/register.
2. Mở cửa sổ lệnh mới tại thư mục gốc. Thay `you@example.com` bằng email vừa đăng ký rồi chạy:

   ```bash
   docker compose exec postgres psql -U postgres -d auth -c "INSERT INTO user_roles (user_id, role_id) SELECT u.id, r.id FROM users u, roles r WHERE u.email = 'you@example.com' AND r.code = 'admin'"
   ```

   Hiện `INSERT 0 1` là thành công. Hiện `INSERT 0 0` là email chưa đúng.
3. Đăng nhập tại http://localhost:3000/admin/login.

### Dừng và chạy lại

| Việc | Lệnh tại thư mục gốc |
| --- | --- |
| Dừng, giữ dữ liệu | `docker compose stop` |
| Chạy lại | `docker compose start` |
| Xóa hết, làm lại từ đầu | `docker compose down -v` (**mất toàn bộ dữ liệu**) |

## Cách dùng

| Bạn muốn | Làm thế nào |
| --- | --- |
| Tìm bài | Mở `/tim-kiem` hoặc nhấn `Ctrl+K` |
| Xem bài đã lưu, lịch sử đọc | Mở `/bai-viet-cua-toi` |
| Sửa hồ sơ, kết nối Telegram | Mở `/ca-nhan` |
| Đổi mật khẩu, bật xác thực hai bước, xóa tài khoản | Mở `/ca-nhan/bao-mat` |
| Xem việc cần xử lý | Mở `/admin` |
| Xem số liệu chi tiết | Mở **Báo cáo** trong menu quản trị rồi chọn chủ đề. Bấm **Tải CSV** để lưu số liệu từng ngày |
| Kiểm tra dịch vụ nào đang lỗi | Mở `/admin/reports/system` |
| Viết bài | Mở `/admin/posts/new`, nhập tiêu đề và nội dung, bấm **Xuất bản**. Muốn đăng sau thì chọn **Thời điểm đăng** rồi bấm **Lên lịch đăng** |
| Lấy lại bài đã xóa | Mở `/admin/posts/trash` rồi bấm **Khôi phục** |
| Kiểm duyệt bình luận | Mở `/admin/comments`. Để duyệt trước khi hiển thị, bật tùy chọn trong `/admin/settings/general` |
| Gửi tin cho người đăng ký | Mở `/admin/newsletter-subscriptions/broadcast` |
| Rút gọn link qua chat | Nhắn “Rút gọn https://example.org/news”, xem lại thẻ rồi bấm Xác nhận. Có thể sao chép link hoặc tải mã QR. |
| So sánh lượt mở giữa các kỳ | Mở `/admin/reports/short-links` hoặc hỏi trợ lý về lượt mở theo ngày, thiết bị, nguồn hoặc chiến dịch. |
| Tạo link rút gọn, xem lượt mở | Mở `/admin/short-links` |
| Cho người khác viết bài | Mở `/admin/permissions`, chọn người dùng rồi gán vai trò |
| Xem ai đã thay đổi gì | Mở `/admin/audit-logs` |
| Nhập, xuất Excel | Bấm **Nhập dữ liệu** hoặc **Xuất Excel** trên trang danh sách |
| Đổi tên trang (mặc định là "App"), logo, liên hệ, mạng xã hội, quy định bình luận hoặc SEO | Mở `/admin/settings/general` |

Bài vừa xuất bản có thể mất vài giây mới hiện ở trang chủ và trang tìm kiếm.

## Hệ thống gồm những gì

```mermaid
flowchart LR
    U[Trình duyệt] --> C[Trang web<br/>Next.js]
    C --> G[Gateway]
    G --> S[7 service .NET]
    S --> D[(PostgreSQL)]
    D -->|Kafka| E[(Tìm kiếm<br/>và báo cáo)]
```

| Service | Phụ trách |
| --- | --- |
| Auth | Tài khoản, đăng nhập, phân quyền |
| Post | Bài viết, danh mục, bình luận, lượt xem, link rút gọn |
| Media | Ảnh và file tải lên |
| Notification | Gửi email và Telegram |
| Jobs | Nhập/xuất file, gửi tin hàng loạt |
| Reporting | Số liệu tổng quan và báo cáo, tình trạng các service |
| Assistant | Trợ lý AI |

## Khi gặp lỗi

| Hiện tượng | Cách xử lý |
| --- | --- |
| Báo `Set POSTGRES_PASSWORD` hoặc `Set JWT_...` | Chưa có `.env` ở thư mục gốc. Làm lại Bước 1. |
| Báo `port is already allocated` | Chương trình khác đang dùng cổng đó. Tắt nó rồi chạy lại Bước 2. |
| Trang mở được nhưng chưa có bài viết | Dữ liệu mẫu đang được nạp. Chờ một lát rồi tải lại trang. |
| Vào `/admin` báo 403 | Tài khoản chưa có quyền. Làm Bước 4, rồi đăng xuất và đăng nhập lại. |
| Link rút gọn báo lỗi hoặc không tìm được sau khi nâng cấp | Làm theo [tài liệu triển khai](DEPLOYMENT.md#short-links) để thêm bảng, cấp quyền và chạy lại cấu hình CDC và Elasticsearch. Trên Windows dùng Git Bash. Kết quả tìm kiếm có thể trễ vài giây. |
| Báo lỗi sau khi cập nhật code mà vẫn giữ dữ liệu cũ | Cơ sở dữ liệu cần chạy [các lệnh nâng cấp](DEPLOYMENT.md#database-upgrades). |
| Không thấy nút trợ lý AI | Chưa điền `AI_API_KEY`. Điền xong thì chạy lại Bước 2. |

Lỗi khác: chạy `docker compose ps -a` để tìm service không ở trạng thái `Up`, rồi xem lỗi bằng `docker compose logs --tail 50 <tên-service>`. Riêng `cdc-init` và `elasticsearch-init` hiện `Exited (0)` là bình thường.

## Tài liệu cho lập trình viên

- [Chạy, gỡ lỗi và kiểm thử](docs/development.md)
- [Bản đồ dự án](docs/project-map.md)
- [Báo cáo quản trị và cách tính số liệu](docs/reports.md)
- [Triển khai lên máy chủ](DEPLOYMENT.md)
- [Giám sát hệ thống](observability/README.md)
