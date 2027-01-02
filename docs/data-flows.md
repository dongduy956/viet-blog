# Dữ liệu, tìm kiếm và Reporting

## Đổi schema PostgreSQL

1. Xác định service sở hữu bảng bằng [bản đồ dự án](project-map.md). Đọc entity, mapping trong `<Service>DbContext`, repository và migration snapshot trong `<Service>.Infrastructure`. Kiểm tra nullable/default, unique index, lọc bản ghi bị xóa và thứ tự cursor theo query liên quan. Với dữ liệu cũ, chọn cách backfill hoặc giá trị mặc định phù hợp với nghiệp vụ.
2. Mỗi service giữ một migration `InitialCreate`. Sau khi sửa entity và mapping, tạo lại nó tại chỗ. Script giữ nguyên mã migration cũ. Ví dụ cho Post, chạy từ gốc repo bằng Git Bash.

   ```sh
   dotnet tool restore --tool-manifest dotnet-tools.json
   bash scripts/db_migration_init.sh Post
   ```

   DB đã áp dụng `InitialCreate` sẽ bỏ qua bản mới, nên cần bước 4.
3. Đối chiếu DB mới từ Compose. [`_init_db.sh`](../_init_db.sh) tạo database và bootstrap schema/seed của Auth, Post, Media, Notification, Jobs. [`_init_reporting_db.sh`](../_init_reporting_db.sh) bootstrap baseline Reporting và ghi lịch sử migration. [`Reporting.Grpc/Program.cs`](../src/Services/Reporting/Reporting.Grpc/Program.cs) chạy `MigrateAsync` lúc khởi động. Với DB bootstrap từ SQL, kiểm tra lịch sử EF thực tế trước khi chọn cách apply để tránh chạy lại `InitialCreate` trên bảng đã có. Các file Compose quyết định script nào được mount và chạy. Repo còn có SQL tham chiếu [`final_microservice.sql`](../final_microservice.sql) và seed bổ sung [`scripts/seed_data.sql`](../scripts/seed_data.sql). PostgreSQL chỉ chạy script trong `docker-entrypoint-initdb.d` khi khởi tạo volume dữ liệu mới.
4. Đưa SQL vào `_init_db.sh`. Phần mà DB đang chạy cũng cần thì viết sao cho chạy lại được, đặt giữa hai dòng chú thích `start`/`end`, rồi ghi lệnh trích đoạn đó vào [DEPLOYMENT.md](../DEPLOYMENT.md#database-upgrades). Cập nhật cả `final_microservice.sql`.
5. Thử truy vấn qua use case trên dữ liệu mới và dữ liệu có trước thay đổi. Nếu test phụ thuộc schema, xem fixture trong `tests/Tests/<service>/host_*.cs` để biết nó khởi tạo bằng EF hay setup khác. [`SqlIndexModelTests`](../tests/Tests/persistence/SqlIndexModelTests.cs) kiểm tra các index quan trọng của model.

## CDC, Kafka và Elasticsearch

Đường dữ liệu điển hình là **PostgreSQL → Debezium CDC → Kafka `cdc.*` → sink của service nguồn → enriched Avro topic → search index và/hoặc Reporting**. Mỗi consumer có topic và group riêng. Đọc cấu hình của đúng resource để biết nơi materialize dữ liệu.

| Khi thay đổi | Nơi cần kiểm tra |
| --- | --- |
| Bảng hoặc quan hệ tham gia CDC | [`_register_cdc.sh`](../_register_cdc.sh) có connector, danh sách bảng và topic prefix của Auth, Post, Media, Notification, Jobs. Đối chiếu khóa bản ghi và schema nguồn mà `*Kafka.cs` đang đọc. Script chờ schema registry sẵn sàng trước khi đăng ký, vì task của connector không tự chạy lại khi lần đầu thất bại. |
| Ánh xạ record enriched | `X.Infrastructure/Sinks/*Kafka.cs` đọc CDC, nạp/enrich dữ liệu từ service nguồn và phát Avro. [`src/Shared/Kafka.Sink`](../src/Shared/Kafka.Sink) xử lý snapshot ban đầu và consumer. Tìm `AddDbSinkServices`/`AddKafkaSinkServices` và cờ `Worker` trong `X.Grpc/Program.cs`. |
| Hợp đồng Kafka enriched | Đổi `.avsc` trong [`src/Contracts/Avro/Schemas`](../src/Contracts/Avro/Schemas). Tái sinh C# trong `Avro/Generated` bằng [`scripts/gen-contracts-avro.ps1`](../scripts/gen-contracts-avro.ps1) với `avrogen` trên `PATH`. Script tái sinh cả thư mục generated từ danh sách schema. Giữ Avro full name, thêm default phù hợp và thử đọc record cũ. Shared key/schema hạ tầng nằm ở [`src/Shared/Kafka.Sink/Avro`](../src/Shared/Kafka.Sink/Avro). |
| Tìm kiếm hoặc filter | Theo `*SearchService.cs`, `*ElsSink.cs` nếu resource có sink riêng, mapping/index của resource, và rule phân trang. Đối chiếu [`_init_elasticsearch.sh`](../_init_elasticsearch.sh) cho bootstrap Compose. [`src/Shared/Elasticsearch`](../src/Shared/Elasticsearch) cung cấp query, index definition và bulk operations. Kiểm tra mapping của index đã tồn tại khi đổi field hoặc analyzer. |
| Thư hoặc thông báo Telegram | Theo [`Contracts/Events`](../src/Contracts/Events), producer ở Auth/Jobs và handler trong `Notification.Infrastructure/Messaging`. Các topic `event_mail` và `event_telegram` phục vụ tác vụ gửi. Kiểm tra cấu trúc payload và template Liquid tương ứng. |
| Thông báo ở chuông | Khi bật `Worker`, `ReaderNotificationWorker` của Auth (theo dõi mới) và Post (bài mới, bình luận, phản hồi và lượt thích bình luận) phát `UserNotificationEvent` vào `event_user_notification`. Post lấy danh sách người theo dõi qua `FollowerDirectory`. Với phản hồi lồng nhau, `parent_id` là gốc luồng và `reply_to_id` là bình luận được trả lời trực tiếp. Notification chống trùng theo cặp `recipient_id, event_id`. Chỉ ghi `notified_at` sau khi phát thành công. Khi nhập dữ liệu cũ vào `posts`, `comments`, `comment_likes` hoặc `user_follows`, đặt sẵn cột này để tránh báo hàng loạt. Xem [nâng cấp DB](../DEPLOYMENT.md#database-upgrades). |

Khi một record đi qua nhiều tầng, kiểm chứng theo thứ tự **bản ghi nguồn → message và key → consumer group → document/index hoặc dòng projection → API**. Thử cập nhật, xóa/tombstone và replay khi luồng có các nhánh đó. Khi bản ghi đã có trong DB nhưng kết quả search/dashboard thiếu, kiểm tra worker, topic, lag và mapping trước khi sửa query. Dùng test `*_kafka_test.cs`, `*_search_sink_test.cs`, `*_search_service_test.cs` hoặc test projection tương ứng làm điểm bắt đầu.

### Tìm kiếm link rút gọn

Bảng `short_links` dùng `REPLICA IDENTITY FULL` để Debezium có dữ liệu cũ trong `before` khi cập nhật hoặc xóa. Connector loại `password_hash` khỏi cả `before` và `after`.

`ShortLinkClickKafka` đọc `cdc.post.public.short_link_clicks` và nạp cả bộ đếm cũ theo ID khi khởi tạo. Mỗi dòng có khóa nghiệp vụ gồm link, ngày Việt Nam, nguồn và thiết bị. ID riêng là khóa bản ghi trên `post.ShortLinkClicks`. Worker gửi giá trị hiện tại nên nhận lại cùng sự kiện không cộng trùng. Bảng này cũng dùng `REPLICA IDENTITY FULL`.

Reporting nhận `post.ShortLinks` và `post.ShortLinkClicks` vào `report_short_links` và `report_short_link_clicks`. Báo cáo ghép theo ID link, bỏ qua link đã xóa và phân nhóm theo cài đặt hiện tại. Ngày mở được lưu dưới dạng mốc UTC ứng với 00 giờ Việt Nam. Số liệu theo kỳ có thể chậm vài giây.

Post nạp các link hiện có theo lô khi khởi tạo. `ShortLinkKafka` đọc `cdc.post.public.short_links`, `cdc.post.public.posts` và `cdc.auth.public.users`. Khi đổi tên tác giả hay tiêu đề, slug bài viết, worker tìm lại các link trỏ tới đối tượng đó. `ShortLinkSearchService` lấy dữ liệu hiện tại từ Post và tên tác giả từ Auth, rồi worker phát bản ghi Avro theo ID link lên `post.ShortLinks`. Link đã xóa có giá trị null để `ShortLinkElsSink` xóa tài liệu trong index `short-links`. Quản trị viên tạo các topic CDC còn thiếu trước khi chạy Post. Khi chưa có offset, consumer CDC dùng `Latest` như các worker khác.

`ShortLinkService.ListAsync` dùng Elasticsearch cho tìm kiếm và lọc, kể cả lúc xuất file. Con trỏ phân trang lấy theo thứ tự trong index. Post nạp lại các ID của trang từ PostgreSQL để trả số lượt mở hiện tại và bỏ qua link đã xóa. Danh sách không lọc, thống kê và chuyển hướng đọc PostgreSQL trực tiếp. Xem [hướng dẫn nâng cấp](../DEPLOYMENT.md#short-links) và [test đồng bộ](../tests/Tests/post/short_link_search_sink_test.cs).

## Dashboard Reporting

Reporting đọc các bảng mirror `report_*` trong DB `reporting`. Các sink trong [`Reporting.Infrastructure/Projections`](../src/Services/Reporting/Reporting.Infrastructure/Projections) nhận enriched Avro từ năm service nguồn. `ReportingMirrorService` hỗ trợ ghi bản chiếu. Tiến độ đồng bộ phụ thuộc consumer offset và dữ liệu Kafka còn lưu.

1. **Metric hoặc bộ lọc mới.** Lần từ `dashboardService.ts` và `app/admin/reports` đến route `/api/admin/dashboard/*`, `reporting.proto`, `ReportingGrpcServiceImpl` và dashboard query trong `Reporting.Application/Services`. Khoảng thời gian lấy từ `ReportPeriod`, tính theo ngày Việt Nam. Kiểm tra permission, đơn vị, giá trị rỗng và dữ liệu trễ. Dashboard độc giả thuộc Post.
2. **Trường chưa có trong mirror.** Trace producer của resource, Avro schema, sink Reporting và entity/mapping/migration của `ReportingDbContext`. Nếu thêm consumer, kiểm tra đăng ký dưới cờ `Worker` trong `Reporting.Grpc/Program.cs`. Cập nhật Protobuf và DTO Client nếu metric được trả ra.
3. **Xác minh.** Chọn test dashboard query, projection, Avro và PostgreSQL trong [`tests/Tests/reporting`](../tests/Tests/reporting) theo phần thay đổi. Khi cần dựng lại dữ liệu, dùng [runbook Reporting rebuild](reporting-dashboard-rebuild.md) để phối hợp việc làm rỗng DB với reset offset. Xem [kế hoạch Reporting](reporting-dashboard-plan.md) để hiểu lý do thiết kế và đối chiếu chi tiết với code hiện tại.
