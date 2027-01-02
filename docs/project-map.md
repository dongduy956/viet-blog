# Bản đồ dự án VietBlog

[AGENTS.md](../AGENTS.md) là quy trình bắt đầu một task. Dùng bảng dưới đây để tìm chủ sở hữu nghiệp vụ và ví dụ gần nhất trong code.

## Kiến trúc

```mermaid
flowchart LR
    UI[Next.js Client] -->|HTTP /api| G[Gateway]
    G -->|gRPC| A[Auth]
    G -->|gRPC| P[Post]
    G -->|gRPC| M[Media]
    G -->|gRPC| N[Notification]
    G -->|gRPC| J[Jobs]
    G -->|gRPC| R[Reporting]
    G -->|gRPC| S[Assistant]
    S -->|Tool đọc dữ liệu| A & P & M & N & J & R
    S -->|HTTPS| AI[Nhà cung cấp AI]
    UI -->|Upload import và WebSocket| J
    M -->|Lưu file| CDN[Cloudinary]
    UI -->|Ảnh từ CDN| CDN
    UI -->|HTTP /uploads khi không dùng CDN| M
    J -->|Stream nguồn hoặc ghi batch| A
    J -->|Stream nguồn hoặc ghi batch| P
    J -->|Stream nguồn| N
    J -->|Event gửi thư và Telegram| K[Kafka]
    K --> N
    K --> R
    K --> E[Elasticsearch qua sink]
```

Các service có database PostgreSQL riêng, trừ Assistant không lưu dữ liệu. Service sở hữu dữ liệu chịu trách nhiệm cập nhật nghiệp vụ. Với dữ liệu cần tra cứu, Elasticsearch và các bảng `report_*` là các bản chiếu được cập nhật bất đồng bộ. Xem [luồng dữ liệu](data-flows.md) khi thay đổi một trường đi qua các bản chiếu.

## Chủ sở hữu nghiệp vụ

Xem [hướng dẫn báo cáo](reports.md) để chọn màn hình theo vai trò, hiểu cách tính và xuất dữ liệu theo ngày.

Đường dẫn trong cột **Bắt đầu** tính từ thư mục của service tương ứng. Với mỗi service `X`, test backend nằm trong `tests/Tests/<x viết thường>/`. Test Client theo tính năng nằm trong [`tests/Client`](../tests/Client).

| Nghiệp vụ | Chủ sở hữu | Bắt đầu |
| --- | --- | --- |
| Đăng nhập bằng mật khẩu/OTP/Google, xác thực hai bước, đăng ký, xác nhận email, refresh/logout, đổi và đặt lại mật khẩu, tự xóa tài khoản | [Auth](../src/Services/Auth) | `AuthGrpcServiceImpl` → `AuthService` cho đăng nhập bằng mật khẩu/OTP và `AccountSecurityService` cho phần còn lại. `SessionIssuer` là nơi duy nhất phát phiên, `CredentialGuard` giới hạn số lần thử. Auth phát mail event, Notification xử lý gửi thư. Client có `authService.ts`, `passwordReset.ts`, `accountSecurityService.ts`, `components/auth`, `app/ca-nhan/bao-mat` và các trang auth công khai/admin. |
| Nhật ký thao tác quản trị | [Auth](../src/Services/Auth) | `AuditInterceptor` trong `Contracts/Common/AuditTrail.cs` chạy ở mọi service và gửi bản ghi về `AuditLogService` của Auth. `GrpcAuthorizationPolicy.AuditedModule` quyết định RPC nào được ghi. Client có `auditLogService.ts` và `app/admin/audit-logs`. |
| User, profile/avatar, follow tác giả, role, permission, cài đặt site | [Auth](../src/Services/Auth) | `UserGrpcServiceImpl`, `RoleGrpcServiceImpl`, `PermissionGrpcServiceImpl`, các application service tương ứng và `SettingService`. Client có `app/admin/{users,roles,permissions,settings}` và `app/{authors,ca-nhan}`. Media lưu file avatar. |
| Bài viết, trạng thái xuất bản, hẹn giờ, phiên bản, thùng rác, chuyển hướng đường dẫn cũ, taxonomy, bình luận, lượt thích và báo cáo bình luận, lượt xem, bookmark, tiến độ đọc | [Post](../src/Services/Post) | `PostGrpcServiceImpl` gọi `PostService` cho thao tác bài viết, `PublicContentService` cho tổng quan public, `PostEngagementService` cho tương tác và `CommentService` cho bình luận. `ReaderNotificationWorker` tìm bài và bình luận mới để báo cho độc giả. Các service `Category`, `Tag`, `Series` xử lý taxonomy. Client có `postService.ts`, `postDrafts.ts`, `publicContentService.ts`, các trang bài viết public/admin và `app/series`. SEO nằm ở `libs/seo.ts`, `publicContent.server.ts`, `app/{sitemap,robots}.ts` và `app/rss.xml`. |
| Upload, metadata, lưu file trên CDN và danh mục media | [Media](../src/Services/Media) | `MediaGrpcServiceImpl` → `MediaApplicationService` → `Media.Infrastructure`. Kiểm tra `Media.Grpc/Program.cs` khi liên quan URL `/uploads`. Client dùng `mediaService.ts` và `app/admin/media`. |
| Chat và báo cáo link rút gọn | [Assistant](../src/Services/Assistant), [Reporting](../src/Services/Reporting) | `ShortLinkTools` tra cứu, `ShortLinkActions` chuẩn bị và thực hiện thao tác khi người dùng xác nhận. `ReportTools` gọi `ShortLinkDashboardService` và `MetricReportService`. Mở `/admin/reports/short-links` để xem theo kỳ. |
| Link rút gọn `/s/<mã>`, mật khẩu link, số lượt mở | [Post](../src/Services/Post) | `ShortLinkGrpcServiceImpl` → `ShortLinkService` cho trang quản trị và số liệu, `ShortLinkVisitService` cho lượt mở và nút chia sẻ. Xem [luồng CDC và tìm kiếm](data-flows.md#tìm-kiếm-link-rút-gọn) để theo dõi đồng bộ từ Post và Auth vào Elasticsearch. Quy tắc mã, địa chỉ đích, nguồn và thiết bị nằm trong `Post.Application/ShortLinks`. Người đọc mở link qua `src/Client/proxy.ts` → `shortLink.server.ts` → `POST /api/short-links/{code}/open`, trang nhập mật khẩu và trang báo lỗi ở `app/s/[code]/[state]`. Client quản trị dùng `shortLinkService.ts` và `app/admin/short-links`, nút chia sẻ dùng `libs/shareLink.ts`. |
| Đăng ký, xác nhận và hủy newsletter, thông báo ở chuông, liên kết Telegram, webhook/polling, gửi email/Telegram | [Notification](../src/Services/Notification) | `NotificationGrpcServiceImpl`, `NewsletterApplicationService`, `UserNotificationService`, `TelegramApplicationService`, `TelegramUpdateProcessor` và `Notification.Infrastructure/Messaging`. `NewsletterLinks` ký các liên kết trong email. Client dùng `notificationService.ts`, `readerNotifications.ts`, `NotificationBell.tsx`, `app/newsletter` và các trang quản lý subscription. |
| Xuất/nhập CSV, XLSX, lịch sử job, broadcast, progress và tải kết quả | [Jobs](../src/Services/Jobs) | `JobGrpcServiceImpl`, `Jobs.Grpc/Services` cho HTTP/WebSocket, `JobService`, `ImportJobService`, `Jobs.Application/Workers` và `Jobs.Infrastructure/Persistence/JobQueue.cs`. Client có `exportJobs.ts`, `importJobs.ts`, `broadcastService.ts`, các tracker và trang broadcast. |
| Tổng quan và các trang báo cáo admin về content, identity, media, notification, broadcast, tình trạng service | [Reporting](../src/Services/Reporting) | `ReportingGrpcServiceImpl` → dashboard service trong `Reporting.Application/Services` → `ReportingDbContext` và repository. Dữ liệu từ `Reporting.Infrastructure/Projections`. Tình trạng service lấy từ `SystemHealthService`. Số liệu nhập/xuất lấy từ `TransferSummaryService` của Jobs. Client dùng `dashboardService.ts`, `libs/adminReports.ts`, `app/admin/page.tsx` và `app/admin/reports`. Dashboard cá nhân của độc giả đi qua `PostGrpcServiceImpl.GetReaderDashboard`. |
| Trợ lý AI: trả lời câu hỏi và làm giúp các thao tác tạo, sửa, xóa qua RPC của các service khác | [Assistant](../src/Services/Assistant) | `AssistantGrpcServiceImpl` → `AssistantChatService` → MCP server `/mcp` → `Assistant.Application/Tools`. Bài hướng dẫn sử dụng nằm trong `Tools/Site/Help`, số liệu theo thời gian lấy từ `MetricReportService` của Reporting. Thao tác được người dùng xác nhận đi qua `POST /api/assistant/actions` → `RunAction` → `ActionRunner` → `Tools/Actions`. Client dùng `assistantService.ts`, `libs/assistantChat.ts` và `components/public/assistant`. Để thêm tool, xem [hướng dẫn](feature-workflows.md#thêm-tool-cho-trợ-lý-ai). |

## Vai trò các tầng

| Vị trí | Thay đổi ở đây khi |
| --- | --- |
| [`src/Client/app`](../src/Client/app), [`components`](../src/Client/components), [`services`](../src/Client/services), [`libs/api`](../src/Client/libs/api) | Sửa route Next, giao diện, trạng thái request, DTO Client hoặc các hàm gọi API. `app/admin/_layout` quản lý điều hướng và quyền hiển thị admin. |
| [`src/Gateway/Gateway.Api`](../src/Gateway/Gateway.Api) | Đổi route HTTP công khai, phân quyền route, ánh xạ request/response, streaming hoặc cross-cutting middleware. `Program.cs` đăng ký cấu hình, `GatewayHandler` chọn route và `GrpcDispatcher` gọi gRPC client. |
| [`src/Contracts`](../src/Contracts) | Đổi `.proto`, schema Avro dùng chung, mail/Telegram event, `ServiceResult`, cursor, quyền hoặc hạ tầng persistence dùng chung. |
| `X.Grpc` | Đổi transport, binding, chuyển đổi kết quả, đăng ký endpoint/worker trong `Program.cs`. |
| `X.Application` | Đổi use case, validation và orchestration. Dùng `Services`, `Interfaces` hoặc thư mục theo luồng của Jobs. |
| `X.Domain` | Đổi entity hoặc interface persistence của service, theo cấu trúc đang dùng tại service đó. |
| `X.Infrastructure` | Đổi DbContext, repository, migrations, adapter tích hợp, Kafka sink hoặc search. Kiểm tra `DependencyInjection.cs` của tầng liên quan khi thêm implementation. |
| [`src/Shared`](../src/Shared) | Đổi hành vi dùng chung của `Kafka.Sink`, `Elasticsearch`, `CronJob` hoặc `Observability`. Kiểm tra caller ở các service dùng thư viện và test tương ứng. |
| [`App.slnx`](../App.slnx), [`Directory.Build.targets`](../Directory.Build.targets), [`.editorconfig`](../.editorconfig) | Đối chiếu project .NET, phiên bản package tập trung và định dạng code. |

## Chỉ mục theo điểm vào

- **HTTP thường.** Tìm `httpPath` trong [Gateway appsettings](../src/Gateway/Gateway.Api/appsettings.json), sau đó tìm `grpcMethod` trong [Protos](../src/Contracts/Protos) và `*.Grpc/Services`. Cùng một service host có thể phục vụ nhiều `serviceName`, như Auth phục vụ `auth`, `user`, `role`, `permission`.
- **HTTP/WebSocket trực tiếp.** Bắt đầu từ `Program.cs` của Jobs cho `/api/imports/*` và `/ws/*`, Media cho `/uploads`, Notification cho Telegram webhook. Xem [luồng triển khai](feature-workflows.md#endpoint-trực-tiếp-và-job-nền) trước khi thêm route.
- **Worker hoặc dữ liệu đến muộn.** Tìm đăng ký ở `Program.cs`/`DependencyInjection.cs`, rồi tra service nguồn, cấu hình Kafka và consumer đúng nhóm trong [luồng dữ liệu](data-flows.md).
