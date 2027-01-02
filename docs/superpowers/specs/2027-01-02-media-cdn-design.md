# Lưu ảnh trên CDN Cloudinary

Trạng thái: đã duyệt ngày 2027-01-02.

## Mục đích

Ảnh không còn nằm trong source, không mất khi deploy, người đọc ở mọi máy đều xem được và chỉ tải đúng cỡ cần dùng.

## Các cách đã cân nhắc

| Cách | Được | Mất |
| --- | --- | --- |
| **Cloudinary free (đã chọn)** | 25 credit/tháng, không cần thẻ, tự resize và nén WebP/AVIF | Tối đa 10 MB và 25 megapixel mỗi ảnh |
| ImageKit free | 20 GB băng thông/tháng | 3 GB lưu trữ, hết băng thông là ngừng trả ảnh |
| Cloudflare R2 | 10 GB, không tính phí băng thông tải ra | Cần tên miền riêng để có cache CDN, phải tự resize |

## Quyết định

- Upload vẫn đi qua Gateway và Media, quyền giữ nguyên. Media đẩy file lên Cloudinary, lưu link CDN và kích thước ảnh.
- Giới hạn mỗi file là 10 MB.
- Đủ ba giá trị cloud name, API key, API secret thì dùng Cloudinary. Điền thiếu thì Media không khởi động. Không điền thì lưu trên đĩa, ngoài thư mục source. Compose production bắt buộc có đủ ba giá trị.
- Mỗi bản ghi nhớ nơi lưu, nên file cũ trên đĩa vẫn xem và xóa được. Không chuyển file cũ lên CDN.
- Xóa file thì xóa trên CDN và cache. CDN lỗi thì giữ bản ghi để thử lại.
- CDN từ chối file thì báo lỗi dữ liệu, CDN không phản hồi thì báo 503. Auth không được lưu avatar khi Media báo lỗi.
- Client tải ảnh theo vài bề rộng cố định: 96, 192, 384, 640, 1080, 1600. Ảnh GIF và ảnh ngoài Cloudinary giữ nguyên.
- Nút ảnh, dán và kéo thả trong trình soạn thảo upload vào thư viện media rồi chèn link (bổ sung cùng ngày). Cần quyền tạo media. Nút lưu bài chờ upload xong.
- Trang đọc bài hiển thị ảnh trong nội dung, tối đa 1080 px trên điện thoại và 1600 px trên màn hình lớn.
- Trang đọc bài hiển thị link dạng `[chữ](địa chỉ)` (bổ sung cùng ngày). Chỉ nhận `https`, `http`, `mailto`, `tel`, đường dẫn trong trang và mục `#`. Link ra ngoài và mọi link trong bản xem trước mở tab mới.

## Ngoài phạm vi

- Chuyển ảnh đã nhúng trong bài cũ lên CDN. Các ảnh này vẫn hiển thị.
- Dọn file không còn được dùng.
