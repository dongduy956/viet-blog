# Reporting rebuild

Reporting rebuild bằng cách replay các enriched Kafka topic vào database report rỗng. Reporting không đọc database của service nguồn và không có hosted service tự truncate dữ liệu.

## Quy trình

1. Dừng `reporting-service` để không có consumer đang ghi.
2. Backup nếu cần, sau đó drop/recreate database `reporting` hoặc truncate toàn bộ 14 bảng report.
3. Reset offset của các Reporting consumer group về đầu các enriched topic, hoặc xóa các group đó để `AutoOffsetReset=Earliest` có hiệu lực khi tạo lại.
4. Khởi động `reporting-service`. Migration tạo schema nếu database vừa được recreate.
5. Các consumer replay dữ liệu còn được giữ trong enriched topics và tiếp tục consume live event.
6. Đối chiếu số liệu dashboard và consumer lag trên hạ tầng Kafka trước khi hoàn tất rollout.

Restart bình thường dùng lại cùng consumer group và tiếp tục từ committed Kafka offsets. Nếu xóa dữ liệu Reporting DB mà không reset/delete offset trước, Kafka có thể tiếp tục ở offset cuối và để database report thiếu dữ liệu.

## Điều kiện trước khi rebuild

- Enriched topics phải còn đủ retained/compacted record để dựng current state.
- Schema Registry phải còn schema ID của các record cần replay.
- Schema + generated Avro dùng chung trong `src/Contracts/Avro` phải giữ wire full name và các field default tương thích với record cũ còn trong topic.
- Không xóa Reporting DB trước khi xác định rõ thao tác reset/delete offset cho các Reporting consumer group.

Nếu topic không còn đủ current state, cần khôi phục dữ liệu Kafka hoặc phát lại snapshot bằng công cụ vận hành riêng của service nguồn. Reporting không thay đổi shared Kafka sink và không tự ép source service chạy lại initial load.

## Kiểm tra sau rebuild

- Đủ 14 bảng mirror và migration đã apply.
- Mỗi Reporting consumer group đã replay từ offset đầu mong muốn.
- Upsert và tombstone của từng topic được phản ánh vào đúng bảng.
- Sáu dashboard trả số liệu hợp lý và áp quyền đúng.
- Kiểm tra `ShortLinkProjectionConsumer` trên `post.ShortLinks` và `ShortLinkClickProjectionConsumer` trên `post.ShortLinkClicks`. So sánh lượt mở của một link trong cùng kỳ tại `/admin/reports/short-links` và trang chi tiết link.
- `/health/ready` xác nhận Reporting DB kết nối được.
