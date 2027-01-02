# Link rút gọn cho VietBlog

Trạng thái: đã duyệt ngày 2027-01-01 (phương án A, thêm mật khẩu tùy chọn cho từng link).

## Mục đích

Có link gọn để chia sẻ bài viết và trang bất kỳ, và biết kênh nào kéo người đọc về. Mục đích này là cách hiểu đã nêu trong lúc trao đổi, người yêu cầu không sửa.

## Ngoài phạm vi

- Link theo dõi riêng từng người nhận trong bản tin (`/b/*`). Giữ nguyên.
- Tiêu đề và ảnh xem trước khi dán link bài lên Facebook/Zalo. Trang bài viết hiện chưa có phần này.
- Nhiều tên miền, chuyển hướng theo quốc gia hoặc thiết bị, giới hạn số lượt mở, nhập link từ file.
- Thành viên thường tự tạo link tới web bất kỳ.

## Điều phải tránh

- Link đã in hoặc đã gửi dẫn sang nội dung khác với lúc phát hành mà không do người quản trị chủ động đổi đích.
- Lộ địa chỉ đích của link có mật khẩu trước khi nhập đúng, kể cả trong mã nguồn trang, thẻ xem trước hoặc API công khai.
- Lưu IP hay dữ liệu nhận dạng người mở link.
- Nút chia sẻ bị hỏng khi phần link ngắn gặp lỗi.

## Các cách đã cân nhắc

| Cách | Được | Mất |
| --- | --- | --- |
| **A. Người có quyền tạo link tới bài viết hoặc web bất kỳ, độc giả nhận link ngắn khi bấm Chia sẻ (đã chọn)** | Dùng được cho bài viết, đối tác, quảng cáo. Ít rủi ro | Thành viên không tự tạo được link ngoài |
| B. Mọi thành viên tạo link tới web bất kỳ | Giống Bitly | Dễ bị dùng để lừa đảo. Phải có báo cáo vi phạm và kiểm duyệt |
| C. Chỉ trỏ tới nội dung VietBlog | An toàn nhất | Không dùng được cho link đối tác, quảng cáo |

Quyết định kỹ thuật của người làm: đặt trong service **Post**, vì link bài viết cần biết đường dẫn và trạng thái mới nhất của bài ngay trong cùng database. Một service riêng phải gọi chéo ở mỗi lượt mở. Dùng lại `/b/*` của Notification không hợp vì link ở đó gắn với từng lượt gửi thư.

## Link

- Dạng `<tên miền>/s/<mã>`. Mã tự sinh gồm 7 ký tự chữ thường và số, bỏ các ký tự dễ nhầm (`0 o 1 l i`). Không phân biệt hoa thường để gõ lại từ bản in vẫn đúng. Khác với ví dụ `aB3xK9` lúc trao đổi.
- Tên tự đặt dài 3 đến 50 ký tự, gồm chữ thường không dấu, số và dấu `-` ở giữa. Nhập hoa thì tự đổi thành thường.
- Mã không đổi được sau khi tạo và không cấp lại sau khi xóa.
- Đích là một **bài viết**, một **tác giả** hoặc một **địa chỉ web**. Bài viết và tác giả được gắn theo id, nên đổi đường dẫn bài vẫn mở đúng.
- Ba nhãn UTM tùy chọn: nguồn, kênh, chiến dịch. Khi mở, nhãn được thêm vào đích và thay nhãn cùng tên đang có.
- Ghi chú, ngày hết hạn, bật/tắt và mật khẩu đều tùy chọn.

## Địa chỉ web được chấp nhận

Chỉ `http` và `https`, tối đa 2048 ký tự, không chứa tài khoản kiểu `https://google.com@trang-khac`. Từ chối `localhost`, tên miền nội bộ, IP nội bộ dù viết ở dạng nào, và chính link ngắn của VietBlog để tránh trỏ vòng. Tên miền của VietBlog được phép.

## Mật khẩu

- Bật hoặc không cho từng link, lúc tạo hoặc khi sửa. Khi sửa có ba lựa chọn: giữ nguyên, đổi, bỏ mật khẩu.
- Dài 6 đến 100 ký tự. Lưu dạng băm, không ai xem lại được, kể cả quản trị viên. Giao diện chỉ hiện link có khóa hay không.
- Chữ có dấu được so sánh như nhau dù bàn phím gõ dấu liền hay tách rời.
- Người mở thấy trang nhập mật khẩu. Trang không cho biết đích là gì. Nhập đúng thì chuyển tới đích và lúc đó mới tính một lượt mở. Nếu đích là tệp tải về, trang còn nút để mở lại.
- Sai 20 lần trong 15 phút thì link đó tạm khóa nhập tới hết 15 phút. Người khác có thể cố tình gây khóa, đổi lại mật khẩu ngắn không bị dò ra. Đây là lựa chọn của người làm.
- Link do nút chia sẻ tạo ra không có mật khẩu.

## Khi mở link

Kiểm tra theo thứ tự: tồn tại, đang bật, chưa hết hạn, đích còn dùng được, mật khẩu.

| Trường hợp | Người mở thấy | Mã HTTP |
| --- | --- | --- |
| Mở được | Chuyển thẳng tới đích. Trình duyệt không lưu lại, nên đổi đích có hiệu lực ngay | 302 |
| Có mật khẩu | Trang nhập mật khẩu | 200 |
| Mã sai hoặc đã xóa | "Không tìm thấy link" | 404 |
| Đã tắt | "Link đã tạm dừng" | 410 |
| Hết hạn | "Link đã hết hạn" | 410 |
| Bài đã gỡ, chưa đăng hoặc đã xóa | "Nội dung không còn" | 410 |
| Hệ thống lỗi | "Chưa mở được link", có nút thử lại | 503 |

Các trang này có tiếng Việt và tiếng Anh, có lối về trang chủ và không cho máy tìm kiếm lập chỉ mục.

## Nút chia sẻ của độc giả

Nút ở trang bài viết và trang tác giả sao chép link ngắn. Mỗi bài, mỗi tác giả có một link cố định, tạo ở lần chia sẻ đầu tiên. Chỉ tạo cho bài đang công khai và tác giả có thật. Khi lỗi, chậm quá 3 giây hoặc link đó đã bị tắt thì sao chép link dài như trước.

## Trang quản trị "Link rút gọn"

- Tìm kiếm, lọc và xuất theo bộ lọc dùng index Elasticsearch `short-links`. Post cập nhật index qua Kafka nên kết quả có thể trễ vài giây. Danh sách không lọc, thống kê và việc mở link đọc trực tiếp PostgreSQL.
- Danh sách có tìm theo mã, ghi chú, đích. Lọc theo trạng thái, loại đích, có mật khẩu hay không, nơi tạo (quản trị hoặc nút chia sẻ). Sắp theo mới nhất hoặc nhiều lượt mở.
- Tạo, sửa, bật/tắt, xóa một hoặc nhiều link, sao chép, tải mã QR (PNG), xuất CSV/XLSX theo bộ lọc đang chọn.
- Link do nút chia sẻ tạo chỉ sửa được ghi chú và bật/tắt. Xóa thì lần chia sẻ sau tạo link mới.
- Trang chi tiết có tổng lượt mở, biểu đồ theo ngày, nguồn và thiết bị trong 7, 30 hoặc 90 ngày.

## Thống kê

- Đếm **lượt mở**, không phải số người. Ngày tính theo giờ Việt Nam.
- Nguồn thuộc một danh sách cố định: Facebook, Zalo, Telegram, Instagram, TikTok, YouTube, X, LinkedIn, Google, tìm kiếm khác, VietBlog, trực tiếp, web khác. Dựa vào trang giới thiệu và ứng dụng đang mở.
- Thiết bị: điện thoại, máy tính bảng, máy tính.
- Không đếm bot, công cụ tạo xem trước và trình duyệt tải trước.
- Chỉ lưu số đếm theo ngày, nguồn và thiết bị. Không lưu IP, không lưu nguyên địa chỉ trang giới thiệu.

## Quyền

Nhóm quyền mới "Link rút gọn" (`short_links`) gồm xem, tạo, sửa, xóa. Vai trò toàn quyền có sẵn. Vai trò khác được cấp ở trang Phân quyền. Cả Gateway và service đều kiểm tra.

## Lỗi và tình huống đồng thời

- Tên tự đặt đã dùng: báo ngay tại ô nhập. Hai người tạo cùng lúc thì một người nhận lỗi này.
- Mã tự sinh trùng: tự sinh lại.
- Hai độc giả cùng chia sẻ một bài lần đầu: cả hai nhận cùng một link.
- Đếm lượt mở lỗi: vẫn chuyển hướng, ghi lỗi vào log.
- Auth ngừng đúng lúc link vừa được lưu: vẫn báo đã lưu, chỉ thiếu tên người tạo hoặc tác giả.
- Nhiều người mở cùng lúc: số đếm cộng dồn đúng.

## Kiểm thử và nghiệm thu

- Test service trên PostgreSQL thật cho từng dòng trong bảng "Khi mở link", mật khẩu, địa chỉ bị từ chối, tình huống đồng thời và thống kê.
- Test Gateway cho route, quyền, và việc đường mở link không dùng chung giới hạn lượt gọi mặc định.
- Test xuất file và test Client cho bộ lọc, quyền, sao chép và đường lui về link dài.
- Mở thật trên trình duyệt: tạo link, mở, nhập mật khẩu sai và đúng, link hết hạn, xem số liệu, trên máy tính và điện thoại.
