# Jobs gRPC — background export, import và broadcast

Jobs có một executable host là `Jobs.Grpc`; gRPC, WebSocket và `JobWorker : BackgroundService`
vẫn chạy chung process, nhưng mã nguồn được tách theo cùng kiến trúc với Auth, Media, Notification và Post:

- `Jobs.Domain`: `JobEntity`, `JobType` và abstraction cho repository, queue, processor, export/import file store, broadcast publisher và notification publisher.
- `Jobs.Application`: authorization/ownership, use case tạo/theo dõi/tải job, import parser/checkpoint, Fluid/Liquid renderer, CSV/XLSX writer và processor orchestration.
- `Jobs.Infrastructure`: PostgreSQL/EF Core, migrations, filesystem, gRPC export reader/import writer và Kafka broadcast publisher.
- `Jobs.Grpc`: chỉ map protobuf, map lỗi transport, stream bytes, cung cấp WebSocket endpoint và composition root.

Dependency chính là `Grpc -> Application -> Domain`; Infrastructure implement các abstraction của Domain và được lắp ghép tại host.

## Luồng xử lý

```text
Admin UI
  POST /api/{resource}/export/jobs { format: "xlsx" | "csv", ...filters }
    Gateway
      JobGrpcService.Create*Export (forward JWT)
        INSERT jobs.jobs -> Pending, trả jobId ngay
  JobWorker claim job -> Processing
    *ExportGrpcService.Stream* -> Auth, Post, Notification hoặc Jobs service
    đọc từng trang cursor, gửi từng bản ghi qua gRPC
    ghi từng dòng vào file .partial -> đóng file -> đổi tên
    Completed hoặc Failed
    Jobs WebSocket /ws/exports phát trạng thái trực tiếp tới user
  UI gửi danh sách jobId cần theo dõi qua socket
    Jobs trả trạng thái hiện tại và tiếp tục đẩy thay đổi
    Completed -> GET /api/jobs/{id}/download -> tự tải file
```

Jobs **không gọi callback HTTP về Gateway**. Worker cập nhật DB và phát sự kiện trực tiếp qua socket trong cùng process Jobs.
Client lưu `jobId` trong `localStorage`, vì vậy có thể F5 hoặc chuyển trang admin rồi tiếp tục theo dõi. Client không gọi API trạng thái
và không chạy polling; khi socket kết nối hoặc kết nối lại, client gửi message `watch` để Jobs trả trạng thái hiện tại.

Nút **Xuất Excel** ở trang Role, User, Post, Category, Series, Tag, đăng ký Email/Telegram và Broadcast mặc định xuất `.xlsx`; menu cho phép chọn CSV.
Xuất toàn bộ kết quả theo bộ lọc của từng màn hình, không chỉ trang hiện tại hoặc các hàng đang chọn. User hỗ trợ
`search`, `isActive`, `roleIds`, `createdAtFrom`, `createdAtTo`; Role hỗ trợ thêm `isSystem`.
Post hỗ trợ `search`, `authorIds`, `categoryIds`, `statuses`, `isFeatured`, `tagIds`, `seriesIds`, khoảng ngày tạo và ngày xuất bản.
Category, Series và Tag hỗ trợ `search`, `isActive` và khoảng ngày tạo. Auth/Post tái sử dụng logic tìm kiếm và cursor pagination hiện có;
Post dùng Elasticsearch khi có bộ lọc như màn hình danh sách.
Đây không phải snapshot giao dịch: dữ liệu thay đổi trong lúc export có thể ảnh hưởng những trang chưa đọc.

Luồng import dùng cùng queue nhưng nhận file trực tiếp tại cổng HTTP/1 `5006`, không đi qua Gateway và không encode Base64:

```text
Admin UI
  POST /api/imports/uploads -> tạo upload session theo user/resource
  GET /api/imports/uploads/{id} -> lấy offset đã lưu để resume
  PUT /api/imports/uploads/{id} + Upload-Offset -> stream từng chunk nối tiếp xuống file .partial
  POST /api/imports/uploads/{id}/seal -> kiểm tra kích thước, stream tính SHA-256 và đổi sang file immutable
  POST /api/imports/jobs -> gắn upload một lần và tạo JobType=Import
  ImportJobProcessor đọc CSV/XLSX theo stream
    chia tối đa 500 dòng hoặc khoảng 1 MiB mỗi batch
    gọi typed gRPC batch tới Auth/Post
    destination lưu receipt theo (jobId, batchIndex, resourceType)
    checkpoint RowsRead + counters sau mỗi batch được acknowledge
  Jobs WebSocket /ws/imports đẩy tiến độ và link báo cáo lỗi CSV
```

Import hỗ trợ `roles`, `users`, `posts`, `categories`, `series`, `tags`; natural key lần lượt là role code,
email/username và slug. Admin UI luôn tiếp tục xử lý các dòng hợp lệ; nếu có dòng lỗi, job tạo báo cáo CSV để
người dùng tải xuống. Retry gửi lại cùng batch sẽ nhận receipt cũ; nếu cùng identity batch nhưng payload khác,
destination trả `import_batch_conflict`.

Với file lớn nên dùng CSV. Worker không nạp toàn file vào RAM, mỗi `JobType` có lane/prefetch riêng và import mặc định
chạy concurrency `2`. XLSX cũng đọc worksheet theo stream, nhưng shared-string table vẫn có giới hạn bảo vệ; file quá lớn
nên chuyển sang CSV.

Luồng broadcast dùng cùng bảng và worker:

```text
Admin UI /admin/newsletter-subscriptions/broadcast
  chọn subscriber Email hoặc Telegram đã opt-in tại /admin/telegram-subscriptions
  POST /api/jobs/broadcasts { channel, subject, content, recipients[], scheduledAt? }
    INSERT JobType=Broadcast -> Pending, lưu ScheduledAt và trả jobId ngay
  JobWorker chỉ claim khi ScheduledAt rỗng hoặc đã tới giờ -> BroadcastJobProcessor
    render subject/content Liquid riêng cho từng recipient
    IBroadcastChannelPublisher theo channel -> Email/Telegram publisher
    publish MailEvent lên event_mail hoặc TelegramEvent lên event_telegram
    cập nhật Progress sau từng recipient
    Completed + ResultJson { total, succeeded, failed, failures[] }
  Notification consume event_mail/event_telegram
    SmtpMailSender gửi email hoặc TelegramBotApiClient gửi tin nhắn bot
  Jobs WebSocket /ws/broadcasts đẩy Pending/Processing/progress/Completed/Failed tới UI
```

`BroadcastChannel` đã định nghĩa `Email`, `Sms`, `Zns`, `Telegram`. Email và Telegram đã có publisher; SMS/ZNS
trả validation error cho đến khi có implementation tương ứng. Recipient Telegram là `telegram_user_id` đã opt-in qua bot.
`scheduledAt` là ISO-8601 UTC tùy chọn; bỏ trống để gửi ngay. Jobs trả lại trường này trong trạng thái job để UI hiển thị lịch gửi.

Telegram luôn được đăng ký ở Jobs và Notification. Notification cần `Telegram:BotToken`/`TELEGRAM_BOT_TOKEN` và
`Telegram:BotUsername`/`TELEGRAM_BOT_USERNAME`. Development dùng `Telegram:PollingEnabled=true`; trong một deployment
chỉ chạy polling trên **một** Notification replica để tránh nhiều client cùng gọi `getUpdates`. Production nên đặt
`Telegram:PollingEnabled=false` và cấu hình `Telegram:WebhookSecretToken`; Telegram gửi update tới
`POST /webhooks/telegram` qua listener HTTP/1 cổng `5104`. Việc đăng ký hoặc xóa webhook được quản lý thủ công qua
Telegram Bot API; Notification service không tự gọi `setWebhook` hoặc `deleteWebhook`.

### Telegram webhook API

Webhook được đăng ký qua Telegram Bot API, không cấu hình trong BotFather. Chữ `bot` và token phải viết liền nhau;
thay `<BOT_TOKEN>` bằng token thật và bỏ các ký tự `<` `>`:

```text
Đăng ký webhook: https://api.telegram.org/bot<BOT_TOKEN>/setWebhook
Kiểm tra webhook: https://api.telegram.org/bot<BOT_TOKEN>/getWebhookInfo
Xóa webhook: https://api.telegram.org/bot<BOT_TOKEN>/deleteWebhook
```

Ví dụ token giả `123456789:AAExampleToken` tạo thành URL
`https://api.telegram.org/bot123456789:AAExampleToken/setWebhook`.

Khi `Telegram:PollingEnabled=false`, service chỉ mở endpoint nhận update. Đăng ký webhook thủ công bằng `curl` và dùng
cùng `WEBHOOK_SECRET` cho `Telegram:WebhookSecretToken` của Notification service:

```bash
BOT_TOKEN="BOT_TOKEN"
WEBHOOK_URL="https://notify.example.com/webhooks/telegram"
WEBHOOK_SECRET="WEBHOOK_SECRET"

curl --request POST \
  "https://api.telegram.org/bot${BOT_TOKEN}/setWebhook" \
  --header "Content-Type: application/json" \
  --data "{\"url\":\"${WEBHOOK_URL}\",\"secret_token\":\"${WEBHOOK_SECRET}\",\"allowed_updates\":[\"message\",\"my_chat_member\"]}"

curl "https://api.telegram.org/bot${BOT_TOKEN}/getWebhookInfo"
```

Trước khi chuyển sang `Telegram:PollingEnabled=true`, xóa webhook thủ công để Telegram cho phép gọi `getUpdates`:

```bash
curl --request POST \
  "https://api.telegram.org/bot${BOT_TOKEN}/deleteWebhook" \
  --header "Content-Type: application/json" \
  --data '{"drop_pending_updates":false}'
```

Admin có hai trang theo dõi:

- `/admin/broadcasts`: danh sách toàn bộ broadcast, lọc theo job ID, trạng thái, loại gửi ngay/lên lịch và ngày tạo.
- `/admin/broadcasts/{id}`: chi tiết template HTML/Liquid, danh sách người nhận, tiến độ và kết quả publish.

Các API đọc dùng quyền `notifications:1`:

- `GET /api/jobs/broadcasts`
- `GET /api/jobs/broadcasts/{id}`

API tạo và preview vẫn dùng quyền `notifications:4`.

## API cho client

```http
POST /api/roles/export/jobs
Authorization: Bearer <access-token>
Content-Type: application/json

{
  "format": "xlsx",
  "search": "editor",
  "isSystem": false,
  "isActive": true,
  "createdAtFrom": "2026-09-01T00:00:00Z",
  "createdAtTo": "2026-09-24T23:59:59Z"
}
```

Các endpoint tạo job còn lại:

- `POST /api/users/export/jobs`
- `POST /api/posts/export/jobs`
- `POST /api/posts/categories/export/jobs`
- `POST /api/posts/series/export/jobs`
- `POST /api/posts/tags/export/jobs`
- `POST /api/notifications/newsletter/subscriptions/export/jobs`
- `POST /api/notifications/telegram/subscriptions/export/jobs`
- `POST /api/jobs/broadcasts/export/jobs`

Import gọi trực tiếp Jobs realtime host bằng JWT:

- `GET /api/imports/templates/{resourceType}?format=csv|xlsx`
- `POST /api/imports/uploads`
- `GET /api/imports/uploads/{uploadId}`
- `PUT /api/imports/uploads/{uploadId}` với header `Upload-Offset`
- `POST /api/imports/uploads/{uploadId}/seal`
- `POST /api/imports/jobs` với `{ "uploadId": 123 }`
- `GET /api/imports/jobs/{jobId}/errors`

Import cần đồng thời quyền create + update (`resource:6`). Upload session, job, WebSocket snapshot và báo cáo lỗi đều
kiểm tra ownership. Client stream file theo chunk 8 MiB, lưu upload session trong `localStorage`, hỏi lại offset sau lỗi mạng
và tiếp tục từ byte đã lưu. Client cũng lưu import `jobId` và theo dõi qua `/ws/imports`, không polling.
Mỗi template CSV/XLSX có sẵn 3 dòng dữ liệu mẫu đã hợp lệ để test nhanh. Template post dùng các username
`sample_author_1`, `sample_author_2`, `sample_author_3` trong template user, nên import user trước khi test post.

Response trả metadata job ngay. Khi socket báo `Completed`, client dùng:

```http
GET /api/jobs/{id}/download
```

Route `GET /api/jobs/{id}` vẫn được giữ cho kiểm tra thủ công/tích hợp khác nhưng tracker UI không sử dụng. Đọc trạng thái/tải file
yêu cầu JWT của chính người tạo job và quyền đọc đúng resource (`roles:1`, `users:1`, `posts:1`, `categories:1`, `series:1`,
`tags:1` hoặc `notifications:1`, hoặc grant-all). Mỗi resource cũng có endpoint đồng bộ cùng đường dẫn nhưng bỏ hậu tố `/jobs`.

Broadcast yêu cầu quyền `notifications:update` (`notifications:4`):

```http
POST /api/jobs/broadcasts
Authorization: Bearer <access-token>
Content-Type: application/json

{
  "channel": "email",
  "subject": "Xin chào {{ recipient.email }}",
  "content": "<p>Nội dung dành cho {{ recipient.displayName }}</p>",
  "recipients": [
    { "subscriberId": 12, "address": "reader@example.com", "displayName": "Reader" },
    { "subscriberId": 0, "address": "manual@example.com" }
  ]
}
```

`POST /api/jobs/broadcasts/preview` nhận cùng `channel`, `subject`, `content` và thêm `recipientAddress`,
`recipientDisplayName`; endpoint render bằng chính Fluid engine của worker nhưng không tạo job và không gửi email.
Liquid model hiện có:

- `recipient.id`, `recipient.email`, `recipient.address`, `recipient.displayName`
- `broadcast.channel`, `broadcast.subject`, `broadcast.createdAtUtc`

Subject được render trước; `broadcast.subject` trong content là subject đã render cho recipient hiện tại.

Realtime kết nối thẳng Jobs tại `/ws/exports`, `/ws/imports` hoặc `/ws/broadcasts`. Message đầu tiên phải là:

```json
{ "type": "authenticate", "accessToken": "<access-token>" }
```

Jobs xác thực JWT, đăng ký socket theo user và chỉ phát `jobId`/trạng thái của user đó.
Sau message `ready`, client gửi danh sách job đang theo dõi:

```json
{ "type": "watch", "jobIds": ["<job-id>"] }
```

Jobs trả snapshot hiện tại qua `export-job-changed`/`import-job-changed`/`broadcast-job-changed`, hoặc message `*-job-missing` tương ứng.
Worker tiếp tục đẩy thay đổi qua cùng socket; broadcast phát cả checkpoint tiến độ sau mỗi người nhận và không cần polling HTTP.

## Cấu hình và chạy local

1. Chuẩn bị PostgreSQL, database `jobs`, Auth service, Post service và các dependency hiện có.
2. Tạo một secret ngẫu nhiên ít nhất 32 ký tự. Cấu hình **cùng giá trị** `Exports__ServiceKey` cho Auth, Post, Notification và Jobs.
   Không ghi secret vào source control; worker dùng service credential, không lưu access/refresh token của người dùng vào bảng job.
3. Jobs dùng `Jwt__PublicKey` khớp khóa ký JWT của Auth. Giá trị mặc định khớp cấu hình development hiện tại của repo.
4. Jobs cần `Kafka__BootstrapServers` để publish vào `event_mail`. SMTP chỉ cấu hình tại Notification service bằng
   `Smtp__Host`, `Smtp__Port`, `Smtp__UseSsl`, `Smtp__Username`, `Smtp__Password`, `Smtp__FromEmail`.
   Tên người gửi lấy theo tên trang web trong Cấu hình chung; đặt `Smtp__FromName` nếu muốn dùng tên khác.
   Telegram yêu cầu `Telegram__BotToken` và `Telegram__BotUsername`. Chạy local bằng `Telegram__PollingEnabled=true`.
   Khi dùng webhook, đặt `Telegram__PollingEnabled=false` và `Telegram__WebhookSecretToken`, sau đó gọi `setWebhook`
   thủ công với cùng secret; public reverse proxy cần chuyển URL webhook HTTPS tới cổng Notification `5104`.
5. Chạy migrations và service:

```powershell
$env:ConnectionStrings__JobsDb = "Host=localhost;Database=jobs;Username=postgres;Password=postgres"
dotnet ef database update `
  --project src/Services/Jobs/Jobs.Infrastructure `
  --startup-project src/Services/Jobs/Jobs.Grpc
dotnet run --project src/Services/Jobs/Jobs.Grpc
```

Đặt biến `Exports__ServiceKey` trước khi chạy service; Auth, Post và Notification cũng cần được restart với biến đó.
Jobs mặc định nghe HTTP/2 ở cổng `5005` cho gRPC và HTTP/1 ở cổng `5006` cho WebSocket.
Gateway dùng `ServiceAddresses__Jobs` trỏ tới cổng `5005`; client dùng `NEXT_PUBLIC_JOBS_REALTIME_URL`
(hoặc `JOBS_REALTIME_URL` lúc build Next) trỏ tới cổng `5006`.
Jobs gọi Auth qua `Jobs__AuthSourceUrl` (mặc định cổng `5001`), Post qua `Jobs__PostSourceUrl` (mặc định cổng `5002`),
Notification qua `Jobs__NotificationSourceUrl` (mặc định cổng `5004`) và source broadcast nội bộ qua `Jobs__JobsSourceUrl` (mặc định cổng `5005`).
Import dùng `Jobs__ImportStoragePath`, `Jobs__ImportMaxUploadBytes`, `Jobs__ImportBatchRows`,
`Jobs__ImportBatchBytes`, `Jobs__ImportTimeoutMinutes`, `Jobs__ImportConcurrency` và
`Jobs__ImportAllowedOrigins`. Ingress/reverse proxy phải cho phép request body streaming tới cổng `5006`; không đặt
buffer toàn bộ request nếu muốn giữ đặc tính memory-bounded.
Cleanup worker dùng cron `Jobs__CleanupCron` (mặc định `0 0 * * *`) để chạy mỗi ngày lúc `00:00`
theo `Jobs__CleanupTimeZoneId` (mặc định `Asia/Ho_Chi_Minh`).
Worker xóa file trước rồi xóa các job `Completed`/`Failed` có `CompletedAt` quá `Jobs__CleanupRetentionHours`
(mặc định 24 giờ), xử lý theo batch `Jobs__CleanupBatchSize` (mặc định 500). Có thể tắt bằng `Jobs__CleanupEnabled=false`.
Mặc định `Jobs:MigrateOnStartup=true`; production có thể apply migrations khi deploy rồi đặt `false`.
Lịch sử migration Jobs đã được khởi tạo lại bằng một migration `InitialCreate` cho bảng `jobs` dùng chung.
Database `jobs` đã chạy migration cũ cần được drop/recreate trước khi apply baseline mới; job/file export cũ không được giữ lại.

Docker Compose có `jobs-service`, volume `jobs-data`, Kafka cho broadcast và biến `EXPORT_SERVICE_KEY` dùng chung Auth/Post/Notification/Jobs.
`_init_db.sh` tạo thêm database `jobs` cho PostgreSQL mới. Với volume PostgreSQL đã tồn tại, cần tạo database này trước.
Trước khi bật Telegram trên database Notification hiện hữu, apply migration `20261005021104_RedesignTelegramSubscriptions`:

```powershell
dotnet ef database update `
  --project src/Services/Notification/Notification.Infrastructure `
  --startup-project src/Services/Notification/Notification.Grpc
```

Production cần mạng nội bộ/TLS cho gRPC. Các route HTTP `/api/imports/*` và WebSocket `/ws/exports`, `/ws/imports`, `/ws/broadcasts` của cổng realtime cần được publish qua ingress
với `https://`/`wss://`; không public cổng gRPC Jobs/Auth ra Internet.

## Streaming, an toàn và vận hành

- Bảng `jobs` là bảng dùng chung cho mọi loại job: `Id` là PostgreSQL `bigint identity`, `JobType` xác định processor,
  `RequestJson` lưu toàn bộ request/metadata của job, `Progress` lưu tiến độ, còn file metadata (`FileName`, `FileKey`,
  `FileSize`), `ResultJson`, lease/thời gian và lỗi là các trường dùng chung.
- Với export, `RequestJson` chứa definition, resource, format, source, URL/method, output headers và protobuf request đã dựng sẵn.
  Worker đọc lại đúng protobuf request này, không dựng lại hoặc lọc lại bộ lọc. File name, key và size được lưu ở các cột dùng chung;
  export hiện không lặp metadata trong `ResultJson`, cột này dành cho kết quả mở rộng của các loại job khác.
- Source được allowlist qua `ExportDefinitionRegistry`; client không được chỉ định URL tùy ý, tránh worker gọi các URL ngoài cấu hình.
- Broadcast hỗ trợ tối đa 500 recipient/job, subject template 500 ký tự và HTML/Liquid content 500.000 ký tự.
  Email được chuẩn hóa, loại trùng và validate trước khi insert job; template cũng được compile trước khi trả job ID.
- Telegram broadcast dùng văn bản thuần, recipient là `telegram_user_id` dương đã opt-in; subject và content sau render cộng
  hai ký tự xuống dòng không được vượt quá 4.096 ký tự.
- Broadcast có thể đặt `ScheduledAt` trong tương lai. Queue lọc thời gian ngay tại truy vấn claim nên job chưa tới lịch không chiếm worker/lease;
  service restart hoặc chạy nhiều replica vẫn dùng cùng lịch đã lưu trong PostgreSQL.
- Worker render và publish Kafka tuần tự, checkpoint `Progress` + `ResultJson` sau từng recipient. Khi lease hết hạn hoặc service restart,
  lần claim tiếp theo tiếp tục từ checkpoint thay vì publish lại toàn bộ danh sách. Lỗi một recipient không dừng toàn job; tối đa 100 địa chỉ lỗi
  được lưu trong `ResultJson` với thông báo tổng quát, không ghi lỗi publisher nhạy cảm ra API. Nếu toàn bộ publish lỗi, job chuyển `Failed`.
  `Completed` tại Jobs nghĩa là toàn bộ message đã được Kafka chấp nhận; việc gửi SMTP sau đó thuộc Notification service.
- Worker claim bằng conditional update trong DB; lease + heartbeat ngăn hai worker cùng công bố kết quả của một job.
- Lease hết hạn được chạy lại từ đầu với file mới; tối đa `MaxAttempts` lần phục hồi. Shutdown mềm trả job về Pending; lỗi nguồn/ghi file chuyển Failed.
- Chỉ file đã đóng hoàn chỉnh mới chuyển Completed. File dở của lần chạy được dọn khi lỗi/shutdown.
- CSV: UTF-8 BOM, CRLF, escape dấu phẩy/nháy/xuống dòng, vô hiệu hóa giá trị bắt đầu bằng công thức.
- Excel: workbook Open XML thật, ghi ZIP/XML tuần tự, không dựng workbook/shared-string table trong RAM. Header đậm, cố định dòng đầu, có filter.
- Excel lưu giá trị dưới dạng text để giữ chính xác ID lớn, Unicode và tránh thực thi công thức. Tự tách sheet khi vượt 1.048.575 dòng dữ liệu; mỗi sheet lặp header.
- Cell Excel trên 32.767 ký tự làm job thất bại thay vì cắt mất dữ liệu; dùng CSV cho trường hợp đó.
- Khi job hoàn tất, client tải response thành Blob và kích hoạt download; không mở hộp chọn thư mục trước khi file sẵn sàng.
- Giới hạn mặc định: worker 30 phút/job, RPC đồng bộ chờ job 35 phút, Gateway và Next proxy 40 phút. Luồng nền không yêu cầu giữ tab ở nguyên trang export.
- Nếu chạy nhiều replica, phải dùng chung DB/storage cho file và thêm Redis pub/sub/backplane để phát realtime xuyên replica.
  Cleanup dùng thao tác xóa có điều kiện và an toàn khi nhiều worker cùng nhìn thấy một batch; file không xóa được sẽ giữ lại job để thử lại ngày sau.
- Khi không xác định được DB đã xác nhận Completed hay chưa do mất kết nối, giữ file hoàn chỉnh để tránh xóa nhầm file của job đã commit; file mồ côi cũng cần được cleanup theo chính sách vận hành.

## Mở rộng export hoặc job khác

Để thêm export, tạo một class model kế thừa `ExportModel<TRequest, TResponse>`, gắn `ExportDefinition` và đánh dấu các property
bằng `ExportColumn(order, Header = "Tên cột", Path = "...")`. `Header` là nhãn hiển thị trong file, còn source path mặc định tự lấy
từ tên property; chỉ khai báo `Path` cho dữ liệu lồng nhau. Registry tự quét model để lấy request/response type, method và mapping cột,
không cần tạo một `ExportSource` riêng cho từng resource. Sau đó thêm use case/API và quyền tương ứng.

Job không phải export có thể dùng lại `JobEntity`, `JobType`, `RequestJson`, `Progress`, các file metadata dùng chung, `ResultJson`, lease và `JobWorker` bằng cách
đăng ký thêm một `IJobProcessor` cho `JobType` mới. Để mở thêm kênh broadcast, implement `IBroadcastChannelPublisher`, trả đúng
`BroadcastChannel` và đăng ký implementation trong DI; use case, queue, Liquid renderer và processor không cần đổi.

## Kiểm thử

```powershell
dotnet test tests/Tests/Tests.csproj --filter "FullyQualifiedName~ImportFlowTests|FullyQualifiedName~ImportTabularReaderTests|FullyQualifiedName~import_destination_test|FullyQualifiedName~BroadcastFlowTests|FullyQualifiedName~JobQueueTests"
cd src/Client
bun x tsc --noEmit
bun test ../../tests/Client
```

Tests tạo PostgreSQL database ngẫu nhiên `jobs_test_<guid>` và dùng TestServer cho gRPC/HTTP: kiểm tra claim/reclaim, permission/ownership theo từng resource,
worker fail/shutdown, client disconnect, background create/poll/download, CSV/Excel streaming, broadcast preview/Liquid/personalization/partial failure,
import upload ownership/hash/seal, parser CSV/XLSX, checkpoint/reclaim, destination receipt replay/conflict, xử lý tiếp
các dòng hợp lệ và sinh báo cáo lỗi, request JSON, registry/model mapping và realtime watch.
Database test được xóa khi fixture kết thúc. Các test này vẫn không thay thế smoke test với Elasticsearch và trình duyệt thật trong môi trường triển khai.
