# Triển khai một tính năng

Chọn service bằng [bản đồ dự án](project-map.md). Dùng các bước dưới đây cho phần của luồng mà yêu cầu tác động.

## API HTTP và gRPC

1. **Route.** Xác định HTTP method, path, input từ path/query/body và response. Tìm route gần nhất trong [`Gateway.Api/appsettings.json`](../src/Gateway/Gateway.Api/appsettings.json). `serviceName` chọn gRPC client và địa chỉ host. `gateway` dùng chung một handler cho `/api/{**path}`. Giữ cách đặt path và quyền của nhóm API đang mở rộng.
2. **Hợp đồng.** Sửa `.proto` trong [`src/Contracts/Protos`](../src/Contracts/Protos) khi hình dạng request/response hoặc RPC thay đổi. [`Contracts.csproj`](../src/Contracts/Contracts.csproj) sinh C# client và server khi build. Giữ nguyên số field đã phát hành và dùng số mới cho field bổ sung. Kiểm tra caller với field thiếu, giá trị mặc định và DTO cũ nếu các phiên bản có thể chạy lệch nhau.
3. **Server.** Implement `*GrpcServiceImpl`, chuyển tiếp `context.CancellationToken`, đưa validation và nghiệp vụ vào application service. Dùng `ServiceResult<T>` và `ToGrpcResponse` theo RPC tương tự để Gateway nhận đúng kết quả và lỗi. Với class hoặc host mới, kiểm tra `MapGrpcService`, DI và `ServiceAddresses`. Với dữ liệu mới, xem [DB và projection](data-flows.md).
4. **Gateway.** Khi public RPC qua HTTP, cập nhật danh sách `Routes`. [`GatewayHandler`](../src/Gateway/Gateway.Api/GatewayHandler.cs) gộp query rồi body rồi path, sau đó [`GrpcDispatcher`](../src/Gateway/Gateway.Api/GrpcDispatcher.cs) bind vào protobuf. Kiểm tra tên path parameter so với request message, mảng trong query/body, enum, `int64` và `StreamFile` nếu có. Gateway dùng [`GrpcResponseJsonFormatter`](../src/Gateway/Gateway.Api/GrpcResponseJsonFormatter.cs) cho protobuf JSON.
5. **Kiểm chứng.** Kiểm tra method + URL thật sự match đúng RPC và Client đọc được body trả về. Chọn test service cho validation, quyền sở hữu và DB. Dùng [`GatewayRouteTests`](../tests/Tests/gateway/GatewayRouteTests.cs) cho route/binding và chạy theo [lệnh kiểm thử](development.md#kiểm-thử).

## Quyền truy cập

- Kiểm tra `requireAuth`, `requiredModule`, `requiredActionBit` của route. Auth cấp claim `perm` và `grant_all_permissions`. [`PermissionChecker`](../src/Contracts/Common/PermissionChecker.cs) là helper kiểm tra bitmask. Dùng seed module/action trong [`_init_db.sh`](../_init_db.sh) và cấu hình route hiện có để đối chiếu mã quyền.
- Đối chiếu quyền ở gRPC bằng [`JwtValidationInterceptor`](../src/Contracts/Common/JwtValidationInterceptor.cs), [`GrpcAuthorizationPolicy`](../src/Contracts/Common/GrpcAuthorizationPolicy.cs) và `ICurrentUser` trong use case. Kiểm tra quyền trên đối tượng với dữ liệu cá nhân, nội dung của tác giả và job theo chủ sở hữu. Với RPC mới, xác định mục tương ứng trong policy, kể cả khi chỉ có caller gRPC.
- Với admin, cập nhật mục điều hướng và ánh xạ path/quyền trong [`app/admin/_layout`](../src/Client/app/admin/_layout) nếu cần. Kiểm tra URL trực tiếp và nút thao tác bên cạnh menu. Kiểm tra các nhánh thiếu phiên đăng nhập, có phiên nhưng thiếu quyền và có quyền. Với luồng public, kiểm tra dữ liệu khách được phép xem và dữ liệu cá nhân hóa khi có phiên.

## Client Next.js

1. Tìm route trong [`app`](../src/Client/app). Dùng `components/public`, `components/admin` hoặc `components/common` cho phần tái sử dụng. Admin có các component Ant Design. Đọc `app/layout.tsx` và `app/admin/layout.tsx` khi thay đổi provider hoặc hành vi chung.
2. Đặt DTO, API call và SWR hook cạnh service tương ứng trong [`services`](../src/Client/services). Dùng `usePublicApi`/`usePrivateApi` và mutation hooks ở [`libs/api/swr.ts`](../src/Client/libs/api/swr.ts), hoặc `publicApi`/`privateApi` cho request gọi trực tiếp. [`base.ts`](../src/Client/libs/api/base.ts) quản lý bearer token, refresh, xử lý lỗi và response. Với form multipart, xem `mediaService.ts`. Với fetch từ Server Component, xem `siteSettings.server.ts`.
3. Dùng kiểu dữ liệu theo DTO tại call site. [`normalize.ts`](../src/Client/libs/api/normalize.ts) xử lý các số protobuf và giữ chuỗi khi giá trị vượt phạm vi integer an toàn của JavaScript. Job ID có đường xử lý giữ dạng chuỗi. Khi thêm danh sách cursor, lần từ helper `CursorPagination` của Contracts đến `useCursorFeed` hoặc pagination của admin và kiểm tra thứ tự, trang cuối, đổi bộ lọc.
4. Giữ `vi.json` và `en.json` có cùng key khi thêm nội dung hiển thị. Kiểm tra `LanguageContext` và `dictionary.ts` để dùng đúng API dịch của component. Kiểm tra loading, rỗng, lỗi và refresh/mutate theo hành vi cần nghiệm thu. Dùng dữ liệu API qua `libs/publicContent.ts` khi sửa trang bài viết công khai.

## Endpoint trực tiếp và job nền

| Luồng | Đường đi cần lần theo |
| --- | --- |
| Media | **Upload** dùng `mediaService.ts` → `/api/media/upload` qua Gateway → `MediaGrpcServiceImpl`. **Đọc file tĩnh** dùng URL do Media trả về và `/uploads` do Media map, mặc định qua cổng HTTP `5103`. Kiểm tra `Storage` trong Media config và cách Post/Auth gọi Media nếu đổi quyền upload. |
| Export | Luồng đồng bộ dùng Gateway `streamFile` → RPC stream của Jobs. Luồng nền tạo job qua Gateway → `JobService` → `JobWorker`/`ExportJobProcessor` → source gRPC của service sở hữu resource. Cập nhật export model/column, bộ lọc và adapter Client tương ứng khi đổi cột hoặc thêm resource. Với thay đổi tải file, kiểm tra cả kết quả stream và lỗi HTTP. |
| Import | Upload, seal, template và error file đi vào `Jobs.Grpc/Services/ImportEndpoints.cs` trên cổng realtime `5006`. Worker đọc theo batch, gọi destination Auth/Post qua `imports.proto`. Khi đổi format hoặc upsert, lần qua `ImportTabularReader`, `ImportJobProcessor`, client gửi batch và destination service. Kiểm tra retry theo checkpoint và batch receipt. |
| Broadcast | `broadcastService.ts` → Gateway → Jobs preview/create → `BroadcastJobProcessor` → publisher email/Telegram → Notification. Kiểm tra Liquid, lịch chạy, đối tượng nhận, trạng thái job và xử lý lỗi từng kênh. |
| Progress | `ExportNotificationEndpoints`, `ImportNotificationEndpoints`, `BroadcastNotificationEndpoints` map `/ws/exports`, `/ws/imports`, `/ws/broadcasts` trên `5006`. Client đi theo `NEXT_PUBLIC_JOBS_REALTIME_URL` và dùng các tracker/hook hiện có. Kiểm tra quyền sở hữu, reconnect và đọc lại trạng thái từ API. |
| Telegram webhook | `TelegramWebhookEndpoints` trong Notification phục vụ `/webhooks/telegram` trên HTTP, mặc định cổng `5104`. `TelegramPollingWorker` và webhook dùng chung `TelegramUpdateProcessor`. Khi sửa nguồn update, kiểm tra phương thức được bật trong cấu hình và contract với Telegram. |

[Jobs README](../src/Services/Jobs/README.md) có contract upload, route, WebSocket và thiết kế streaming. Đối chiếu cấu hình runtime với `Jobs.Grpc/Program.cs`, `Jobs.Application/DependencyInjection.cs` và `Jobs.Grpc/appsettings.json` khi vận hành hoặc chạy local.

## Ví dụ từ một prompt

**“Thêm thông tin vào chi tiết bài viết public.”** Bắt đầu ở [`app/posts/[slug]/page.tsx`](../src/Client/app/posts/%5Bslug%5D/page.tsx) → `postService.ts#usePostBySlug` → `GET /api/posts/slug/{slug}` → `post.proto#GetPublicPost` → `PostGrpcServiceImpl.GetPublicPost` → `PostService.GetPublicAsync`. Tìm nguồn trường trong Post hoặc dữ liệu được bổ sung từ service khác. Nếu trường đã có trong response, sửa DTO/giao diện. Nếu thiếu, nối từ nguồn qua `PostDetail` đến Client và kiểm tra quyền xem. Chạy test `public_post_service_test.cs` và `publicContent.test.ts` theo phần đã sửa.

**“Thêm bộ lọc vào danh sách admin và file xuất.”** Bắt đầu từ trang admin và service Client của resource, lần sang route list và route export. Đối chiếu điều kiện lọc trong application/search service với source stream và export request của Jobs. Giữ cùng ngữ nghĩa cho bộ lọc, bỏ tham số cursor của trang khi tạo export toàn bộ kết quả. Kiểm tra list, file xuất và nhánh giá trị rỗng hoặc `false`.
