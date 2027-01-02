# Triển khai một tính năng

Chọn service bằng [bản đồ dự án](project-map.md). Dùng các bước dưới đây cho phần của luồng mà yêu cầu tác động.

## API HTTP và gRPC

1. **Route.** Xác định HTTP method, path, input từ path/query/body và response. Tìm route gần nhất trong [`Gateway.Api/appsettings.json`](../src/Gateway/Gateway.Api/appsettings.json). `serviceName` chọn gRPC client và địa chỉ host. `gateway` dùng chung một handler cho `/api/{**path}`. Giữ cách đặt path và quyền của nhóm API đang mở rộng.
2. **Hợp đồng.** Sửa `.proto` trong [`src/Contracts/Protos`](../src/Contracts/Protos) khi hình dạng request/response hoặc RPC thay đổi. [`Contracts.csproj`](../src/Contracts/Contracts.csproj) sinh C# client và server khi build. Giữ nguyên số field đã phát hành và dùng số mới cho field bổ sung. Kiểm tra caller với field thiếu, giá trị mặc định và DTO cũ nếu các phiên bản có thể chạy lệch nhau.
3. **Server.** Implement `*GrpcServiceImpl`, chuyển tiếp `context.CancellationToken`, đưa validation và nghiệp vụ vào application service. Dùng `ServiceResult<T>` và `ToGrpcResponse` theo RPC tương tự để Gateway nhận đúng kết quả và lỗi. Với class hoặc host mới, kiểm tra `MapGrpcService`, DI và `ServiceAddresses`. Với dữ liệu mới, xem [DB và projection](data-flows.md).
4. **Gateway.** Khi public RPC qua HTTP, cập nhật danh sách `Routes`. [`GatewayHandler`](../src/Gateway/Gateway.Api/GatewayHandler.cs) gộp query rồi body rồi path, sau đó [`GrpcDispatcher`](../src/Gateway/Gateway.Api/GrpcDispatcher.cs) bind vào protobuf. Kiểm tra tên path parameter so với request message, mảng trong query/body, enum, `int64` và `StreamFile` nếu có. Với RPC trả `stream` message thay vì file, đặt `streamJson: true`: Gateway gửi mỗi message thành một dòng JSON ngay khi nhận được. Lỗi trước dòng đầu giữ nguyên mã HTTP, lỗi sau đó là dòng cuối `{"hasError":true,"statusCode":...,"errors":[...]}`. Mẫu là route `/api/assistant/ask`. Gateway dùng [`GrpcResponseJsonFormatter`](../src/Gateway/Gateway.Api/GrpcResponseJsonFormatter.cs) cho protobuf JSON.
5. **Kiểm chứng.** Kiểm tra method + URL thật sự match đúng RPC và Client đọc được body trả về. Chọn test service cho validation, quyền sở hữu và DB. Dùng [`GatewayRouteTests`](../tests/Tests/gateway/GatewayRouteTests.cs) cho route/binding và chạy theo [lệnh kiểm thử](development.md#kiểm-thử).

## Quyền truy cập

- Kiểm tra `requireAuth`, `requiredModule`, `requiredActionBit` của route. Auth cấp claim `perm` và `grant_all_permissions`. [`PermissionChecker`](../src/Contracts/Common/PermissionChecker.cs) là helper kiểm tra bitmask. Dùng seed module/action trong [`_init_db.sh`](../_init_db.sh) và cấu hình route hiện có để đối chiếu mã quyền.
- Đối chiếu quyền ở gRPC bằng [`JwtValidationInterceptor`](../src/Contracts/Common/JwtValidationInterceptor.cs), [`GrpcAuthorizationPolicy`](../src/Contracts/Common/GrpcAuthorizationPolicy.cs) và `ICurrentUser` trong use case. Kiểm tra quyền trên đối tượng với dữ liệu cá nhân, nội dung của tác giả và job theo chủ sở hữu. Với RPC mới, xác định mục tương ứng trong policy, kể cả khi chỉ có caller gRPC. RPC thay đổi dữ liệu có khai báo module và quyền khác đọc sẽ tự vào nhật ký thao tác, trừ các method bắt đầu bằng `List` hoặc `Get`. Đặt tên method theo đó và không đưa bí mật vào field có tên lạ: `AuditTrail` chỉ bỏ các field nhạy cảm mà nó biết tên.
- Với admin, cập nhật mục điều hướng và ánh xạ path/quyền trong [`app/admin/_layout`](../src/Client/app/admin/_layout) nếu cần. Kiểm tra URL trực tiếp và nút thao tác bên cạnh menu. Kiểm tra các nhánh thiếu phiên đăng nhập, có phiên nhưng thiếu quyền và có quyền. Với luồng public, kiểm tra dữ liệu khách được phép xem và dữ liệu cá nhân hóa khi có phiên.

## Client Next.js

1. Tìm route trong [`app`](../src/Client/app). Dùng `components/public`, `components/admin` hoặc `components/common` cho phần tái sử dụng. Admin có các component Ant Design. Đọc `app/layout.tsx` và `app/admin/layout.tsx` khi thay đổi provider hoặc hành vi chung.
2. Đặt DTO, API call và SWR hook cạnh service tương ứng trong [`services`](../src/Client/services). Dùng `usePublicApi`/`usePrivateApi` và mutation hooks ở [`libs/api/swr.ts`](../src/Client/libs/api/swr.ts), hoặc `publicApi`/`privateApi` cho request gọi trực tiếp. [`base.ts`](../src/Client/libs/api/base.ts) quản lý bearer token, refresh, xử lý lỗi và response. Với form multipart, xem `mediaService.ts`. Với fetch từ Server Component, xem `siteSettings.server.ts`.
3. Dùng kiểu dữ liệu theo DTO tại call site. [`normalize.ts`](../src/Client/libs/api/normalize.ts) xử lý các số protobuf và giữ chuỗi khi giá trị vượt phạm vi integer an toàn của JavaScript. Job ID có đường xử lý giữ dạng chuỗi. Khi thêm danh sách cursor, lần từ helper `CursorPagination` của Contracts đến `useCursorFeed` hoặc pagination của admin và kiểm tra thứ tự, trang cuối, đổi bộ lọc.
4. Giữ `vi.json` và `en.json` có cùng key khi thêm nội dung hiển thị. Kiểm tra `LanguageContext` và `dictionary.ts` để dùng đúng API dịch của component. Kiểm tra loading, rỗng, lỗi và refresh/mutate theo hành vi cần nghiệm thu. Dùng dữ liệu API qua `libs/publicContent.ts` khi sửa trang bài viết công khai.

## Thêm một cài đặt chung

Cài đặt ở `/admin/settings/general` nằm trong bảng `settings` của Auth. Thêm cài đặt mới không cần migration: khóa chưa có trong DB sẽ dùng giá trị mặc định.

1. **Khai báo.** Thêm khóa vào [`SettingKeys`](../src/Contracts/Common/SettingKeys.cs), rồi thêm giá trị mặc định, mô tả và cách kiểm tra vào [`SettingDefinition`](../src/Services/Auth/Auth.Application/Services/SettingDefinition.cs). Mọi cài đặt khai báo ở đây đều công khai qua `GET /api/settings/public`, nên không đặt secret vào đây.
2. **Client.** Đọc giá trị trong `resolveSiteSettings` ở [`siteSettings.ts`](../src/Client/services/siteSettings.ts) và thêm ô nhập có `name` là khóa vào [trang cài đặt](../src/Client/app/admin/settings/general/page.tsx). Gateway bỏ trường `value` khi giá trị rỗng.
3. **Service khác.** Nếu Post, Notification hoặc service khác cần giá trị, thêm vào [`SiteSettingsReader`](../src/Contracts/Common/SiteSettingsReader.cs). Lớp này nhớ giá trị 30 giây và giữ giá trị gần nhất khi Auth không trả lời.
4. **Trợ lý AI.** Cập nhật [`admin_settings.md`](../src/Services/Assistant/Assistant.Application/Tools/Site/Help/admin_settings.md) và danh sách khóa của tool `admin_settings_update`.

## Endpoint trực tiếp và job nền

| Luồng | Đường đi cần lần theo |
| --- | --- |
| Media | **Upload** dùng `mediaService.ts` → `/api/media/upload` qua Gateway → `MediaGrpcServiceImpl`. `FileStorageRouter` đẩy file lên Cloudinary, hoặc lưu trên đĩa khi chưa có key. **Đọc file** dùng URL do Media trả về: link CDN, hoặc `/uploads` do Media map qua cổng HTTP `5103`. Client hiện ảnh bằng `components/common/MediaImage.tsx` để tải đúng cỡ. Kiểm tra `Storage` trong Media config và cách Post/Auth gọi Media nếu đổi quyền upload. |
| Export | Luồng đồng bộ dùng Gateway `streamFile` → RPC stream của Jobs. Luồng nền tạo job qua Gateway → `JobService` → `JobWorker`/`ExportJobProcessor` → source gRPC của service sở hữu resource. Cập nhật export model/column, bộ lọc và adapter Client tương ứng khi đổi cột hoặc thêm resource. Với thay đổi tải file, kiểm tra cả kết quả stream và lỗi HTTP. |
| Import | Upload, seal, template và error file đi vào `Jobs.Grpc/Services/ImportEndpoints.cs` trên cổng realtime `5006`. Worker đọc theo batch, gọi destination Auth/Post qua `imports.proto`. Khi đổi format hoặc upsert, lần qua `ImportTabularReader`, `ImportJobProcessor`, client gửi batch và destination service. Kiểm tra retry theo checkpoint và batch receipt. |
| Broadcast | `broadcastService.ts` → Gateway → Jobs preview/create → `BroadcastJobProcessor` → publisher email/Telegram → Notification. Kiểm tra Liquid, lịch chạy, đối tượng nhận, trạng thái job và xử lý lỗi từng kênh. |
| Progress | `ExportNotificationEndpoints`, `ImportNotificationEndpoints`, `BroadcastNotificationEndpoints` map `/ws/exports`, `/ws/imports`, `/ws/broadcasts` trên `5006`. Client đi theo `NEXT_PUBLIC_JOBS_REALTIME_URL` và dùng các tracker/hook hiện có. Kiểm tra quyền sở hữu, reconnect và đọc lại trạng thái từ API. |
| Telegram webhook | `TelegramWebhookEndpoints` trong Notification phục vụ `/webhooks/telegram` trên HTTP, mặc định cổng `5104`. `TelegramPollingWorker` và webhook dùng chung `TelegramUpdateProcessor`. Khi sửa nguồn update, kiểm tra phương thức được bật trong cấu hình và contract với Telegram. |

[Jobs README](../src/Services/Jobs/README.md) có contract upload, route, WebSocket và thiết kế streaming. Đối chiếu cấu hình runtime với `Jobs.Grpc/Program.cs`, `Jobs.Application/DependencyInjection.cs` và `Jobs.Grpc/appsettings.json` khi vận hành hoặc chạy local.

## Thêm tool cho trợ lý AI

Tool là các hàm trong [`Assistant.Application/Tools`](../src/Services/Assistant/Assistant.Application/Tools). AI đọc tên và mô tả của chúng để tự chọn, nên thêm tool không cần sửa phần chat, Gateway hay Client. Tool đọc dữ liệu làm theo các bước ngay dưới đây. Tool tạo, sửa, xóa làm thêm [phần sau](#tool-tạo-sửa-xóa). Ở lượt đầu AI bắt buộc phải chọn một tool để không tự bịa số liệu. Lời chào và câu ngoài phạm vi đi qua [`reply_without_lookup`](../src/Services/Assistant/Assistant.Application/Chat/DirectReply.cs).

| Nhóm | Ai thấy | Trả lời về |
| --- | --- | --- |
| `Posts`, `Site` | Mọi người | Bài viết, chủ đề, tác giả, số liệu và thông tin công khai, cách dùng trang |
| `Me` | Người đã đăng nhập | Dữ liệu của chính người hỏi |
| `Admin` | Người có quyền tương ứng | Báo cáo, nội dung, người dùng, đăng ký nhận tin, broadcast, job, cài đặt, tình trạng service |

Trước khi viết tool mới, xem câu hỏi có thuộc tool sẵn có không. Số liệu theo thời gian thường chỉ cần thêm một metric vào [`MetricReportService`](../src/Services/Reporting/Reporting.Application/Services/MetricReportService.cs) cho `admin_report`. Câu hỏi "làm thế nào" chỉ cần sửa hoặc thêm bài trong [`Tools/Site/Help`](../src/Services/Assistant/Assistant.Application/Tools/Site/Help).

1. **Chọn RPC.** Dùng RPC có sẵn hoặc thêm RPC mới ở service sở hữu dữ liệu. Xác nhận RPC tự kiểm tra quyền trong [`GrpcAuthorizationPolicy`](../src/Contracts/Common/GrpcAuthorizationPolicy.cs), vì Assistant chỉ chuyển tiếp token của người hỏi. Nếu là service chưa từng gọi, đăng ký gRPC client trong [`DependencyInjection.cs`](../src/Services/Assistant/Assistant.Application/DependencyInjection.cs) và thêm địa chỉ vào `ServiceAddresses` của appsettings và Compose.
2. **Viết hàm.** Đặt tên `<nhóm>_<hành động>`, trả `ToolResult<T>` với số dòng có giới hạn. Gọi service qua `ToolCall` để lỗi được viết thành câu AI hiểu, và kiểm tra tham số bằng `ToolInput`. Các trang cần hiện thành thẻ bấm được thì đưa vào `References`, đường dẫn phải bắt đầu bằng `/`. Class mới có `[McpServerToolType]` được đăng ký tự động.
3. **Che dữ liệu cá nhân.** Mọi thứ tool trả về đều được gửi tới nhà cung cấp AI. Không trả email, số điện thoại, tài khoản Telegram hay địa chỉ người nhận. Chữ do người dùng nhập, như bình luận, phản hồi, tên file, phải đi qua [`PersonalData.Redact`](../src/Services/Assistant/Assistant.Application/Tools/PersonalData.cs). Test `no_tool_returns_contact_details` tự quét mọi tool, kể cả tool mới.
4. **Mô tả.** Viết bằng tiếng Anh: khi nào dùng, khi nào không dùng, kèm vài từ tiếng Việt người hỏi hay gõ, ví dụ `("nhiều view", "hot")`. Lỗi gửi cho AI (`McpException`) cũng viết tiếng Anh. Câu trả lời cho người dùng vẫn theo ngôn ngữ họ chọn trên giao diện, do `SystemPrompt` quy định. Đây là thứ AI dựa vào để phân biệt các tool gần giống nhau.
5. **Khai báo quyền.** Gắn `[AllowAnonymous]` cho dữ liệu công khai, `[Authorize]` cho dữ liệu của chính người hỏi, `[RequirePermission(module, bit)]` cho dữ liệu cần một quyền cụ thể, hoặc `[RequireStaff]` khi chỉ cần có quyền quản trị bất kỳ. Với `[RequireStaff]`, hàm phải tự bỏ phần người hỏi không được xem bằng `ToolContext`. Người không đủ quyền sẽ không thấy tool, và AI cũng không.
6. **Kiểm chứng.** Thêm test gọi tool qua `/mcp` trong [`site_tools_test.cs`](../tests/Tests/assistant/site_tools_test.cs), gồm cả trường hợp thiếu quyền. Thêm ít nhất 4 câu hỏi mẫu vào [`tool_selection_cases.json`](../tests/Tests/assistant/tool_selection_cases.json), với `as` là `member` hoặc `staff` nếu cần đăng nhập. Sau đó bấm **Debug Test** ở `selects_expected_tools` trong [`tool_selection_live_test.cs`](../tests/Tests/assistant/tool_selection_live_test.cs) để hỏi AI thật và chắc tool mới không làm AI chọn nhầm tool cũ. Đặt biến `ASSISTANT_LIVE_TOOLS` để chỉ hỏi về vài tool và đỡ tốn quota.

Khi đổi một tính năng mà người dùng nhìn thấy, sửa luôn bài tương ứng trong `Tools/Site/Help`. Trợ lý hướng dẫn theo đúng nội dung các bài này.

### Tool tạo, sửa, xóa

AI không tự thay đổi được dữ liệu. Tool chỉ chuẩn bị một thẻ xác nhận. Khi người dùng bấm **Xác nhận**, Client gọi `POST /api/assistant/actions`, và `ActionRunner` gọi RPC của service sở hữu dữ liệu bằng token của chính người đó. Vì vậy quyền luôn do service kiểm tra, và một bình luận chứa lời dụ AI cũng không tự gây ra thay đổi.

Các tool này nằm trong [`Tools/Actions`](../src/Services/Assistant/Assistant.Application/Tools/Actions). Để thêm một tool:

1. **Khai báo lệnh.** Tạo một `record` chứa đúng những gì sẽ làm, với id đã tìm ra thay cho tên người dùng gõ. Tên `record` là `operation` của thẻ. Nội dung này đi qua trình duyệt, nên coi nó như dữ liệu người dùng tự nhập.
2. **Viết tool.** Gắn `[RequirePermission]` với bit 2, 4 hoặc 8. Tìm đối tượng bằng `NameMatch.Certain` hoặc các lớp `*Lookup`, vì tên na ná là nhầm đối tượng. Kiểm tra đầu vào rồi trả `Proposal.Of(tiêu đề, các dòng chi tiết, lệnh)`. Các dòng chi tiết phải cho người dùng thấy đủ thứ sắp thay đổi. Đặt `dangerous: true` khi không khôi phục được hoặc ảnh hưởng nhiều người.
3. **Viết phần thực hiện.** Cài `IActionHandler<TCommand>` cho lệnh đó, kiểm tra lại quyền và giới hạn rồi gọi RPC. Khi sửa, đọc lại bản ghi hiện tại và giữ nguyên các trường không đổi. Handler được đăng ký tự động.
4. **Trả kết quả.** Câu thông báo viết theo ngôn ngữ giao diện. Khi chỉ làm được một phần, đặt `Partial` để thẻ và AI không coi là đã xong. Thứ chỉ được hiện một lần, như mật khẩu đầu tiên, đặt vào `secret`. Nó không bao giờ được gửi cho AI.
5. **Kiểm chứng.** Thêm trường hợp vào `ActionSamples` trong [`assistant_actions_test.cs`](../tests/Tests/assistant/assistant_actions_test.cs), cùng test thiếu quyền, và 4 câu hỏi mẫu như trên.

## Ví dụ từ một prompt

**“Thêm thông tin vào chi tiết bài viết public.”** Bắt đầu ở [`app/posts/[slug]/page.tsx`](../src/Client/app/posts/%5Bslug%5D/page.tsx) → `postService.ts#usePostBySlug` → `GET /api/posts/slug/{slug}` → `post.proto#GetPublicPost` → `PostGrpcServiceImpl.GetPublicPost` → `PostService.GetPublicAsync`. Tìm nguồn trường trong Post hoặc dữ liệu được bổ sung từ service khác. Nếu trường đã có trong response, sửa DTO/giao diện. Nếu thiếu, nối từ nguồn qua `PostDetail` đến Client và kiểm tra quyền xem. Chạy test `public_post_service_test.cs` và `publicContent.test.ts` theo phần đã sửa.

**“Thêm bộ lọc vào danh sách admin và file xuất.”** Bắt đầu từ trang admin và service Client của resource, lần sang route list và route export. Đối chiếu điều kiện lọc trong application/search service với source stream và export request của Jobs. Giữ cùng ngữ nghĩa cho bộ lọc, bỏ tham số cursor của trang khi tạo export toàn bộ kết quả. Kiểm tra list, file xuất và nhánh giá trị rỗng hoặc `false`.
