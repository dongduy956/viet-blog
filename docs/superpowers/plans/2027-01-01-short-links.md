# Link rút gọn Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Link ngắn `/s/<mã>` có mật khẩu tùy chọn, hạn dùng, thống kê, trang quản trị và nút chia sẻ cho độc giả.

**Architecture:** Service Post sở hữu bảng `short_links` và `short_link_clicks`, phục vụ qua `ShortLinkGrpcService`. Next `proxy.ts` bắt `/s/:code`, hỏi Gateway rồi trả 302 hoặc hiện trang `/s/[code]/[state]` với mã 200/404/410/503. Jobs xuất file từ `ShortLinkExportGrpcService`.

**Tech Stack:** .NET 10, EF Core/PostgreSQL, gRPC, Next.js 16, Ant Design 6 (`QRCode` có sẵn), SWR, Bun test, xUnit.

**Spec:** [2027-01-01-short-links-design.md](../specs/2027-01-01-short-links-design.md)

## Global Constraints

- Mã tự sinh: 7 ký tự từ `23456789abcdefghjkmnpqrstuvwxyz`. Tên tự đặt: 3 đến 50 ký tự `a-z 0-9 -`, không bắt đầu hay kết thúc bằng `-`. So sánh sau khi đổi về chữ thường. Không đổi, không cấp lại.
- URL: chỉ `http`/`https`, tối đa 2048 ký tự, không có tài khoản trong URL, không nội bộ, không trỏ tới `/s/*` của chính trang.
- Mật khẩu: 6 đến 100 ký tự, băm bằng `PasswordHasher`. Sai 20 lần trong 15 phút thì khóa nhập tới hết 15 phút.
- Không lưu IP, user agent hay URL giới thiệu. Ngày tính theo UTC+7.
- Quyền `short_links`: 1 xem, 2 tạo, 4 sửa, 8 xóa, kiểm tra ở cả Gateway và `GrpcAuthorizationPolicy`.
- `vi.json` và `en.json` cùng key. Không thêm thư viện.
- Không commit: người dùng chưa yêu cầu.

## Review Focus

- Sửa link đúng lúc có người mở: số lượt mở không bị ghi đè về số cũ.
- Dán nguyên link ngắn hoặc URL có `?utm_content=` vào ô tìm kiếm: vẫn tìm được, không bị bộ lọc XSS của Gateway chặn.
- Bài đổi đường dẫn rồi mở link cũ: tới đường dẫn mới.
- Nhiều người gửi mật khẩu sai cùng lúc: không vượt quá 20 lần thử.
- Link không có mật khẩu bị gọi thẳng API mở khóa, hoặc link có mật khẩu bị gọi API mở: không lộ đích.

---

### Task 1: Luật thuần cho đích, UTM và phân loại người mở

**Files:** Create `src/Services/Post/Post.Application/ShortLinks/{ShortLinkTargets,ShortLinkVisitors,ShortLinkCodes,ShortLinkOptions}.cs`. Test `tests/Tests/post/short_link_rules_test.cs`.

**Interfaces — Produces:**
- `ShortLinkTargets.TryNormalize(string? raw, string? publicUrl, out string url) : bool`
- `ShortLinkTargets.WithCampaign(string url, string? source, string? medium, string? campaign) : string` (nhận cả đường dẫn tương đối)
- `ShortLinkCodes.Create() : string`, `ShortLinkCodes.Normalize(string) : string`, `ShortLinkCodes.IsValid(string) : bool`
- `ShortLinkVisitors.IsAutomated(string? userAgent) : bool`, `.Source(string? referrer, string? userAgent, string? host) : string`, `.Device(string? userAgent) : string`
- `ShortLinkOptions { string PublicUrl }`, section `ShortLinks`

- [x] **Test** `accepts_web_addresses` và `refuses_dangerous_addresses` với: `javascript:alert(1)`, `data:text/html,x`, `ftp://a.vn`, `//a.vn`, `https://google.com@evil.vn`, `http://localhost`, `http://localhost.`, `http://intranet`, `http://a.local`, `http://127.0.0.1`, `http://2130706433`, `http://0x7f.1`, `http://10.1.2.3`, `http://172.16.0.1`, `http://192.168.1.1`, `http://169.254.169.254`, `http://[::1]`, `http://[::ffff:10.0.0.1]`, `http://[fd00::1]`, URL dài 2049 ký tự, `https://vietblog.vn/s/abc` và `https://VIETBLOG.vn/S/abc` khi `publicUrl = https://vietblog.vn`.
- [x] **Test** `campaign_labels_replace_existing_ones`: `https://a.vn/p?utm_source=old&x=1#top` + `facebook` → `https://a.vn/p?x=1&utm_source=facebook#top`; `/posts/a` + chiến dịch `Tết 2027` → `/posts/a?utm_campaign=T%E1%BA%BFt%202027`; không nhãn thì giữ nguyên.
- [x] **Test** phân loại nguồn, thiết bị, bot. Máy hãng `CUBOT` là người thật.
- [x] Chạy, thấy lỗi; viết code; chạy `dotnet test tests/Tests/Tests.csproj --filter short_link_rules_test`, tất cả đạt.

### Task 2: Lưu trữ

**Files:** Create `Post.Domain/Entities/ShortLinkEntity.cs`. Modify `IPostRepositories.cs`, `IPostUnitOfWork.cs`, `PostDbContext.cs`, `PostRepositories.cs`, `PostUnitOfWork.cs`, `Post.Infrastructure/DependencyInjection.cs`, `_init_db.sh`, `final_microservice.sql`. Regenerate migration `InitialCreate`. Test `tests/Tests/persistence/SqlIndexModelTests.cs`.

**Interfaces — Produces:** `IShortLinkRepository : IRepository<ShortLinkEntity>` với `IQueryable<ShortLinkClickEntity> Clicks { get; }`, `RecordClickAsync(long id, DateOnly day, string source, string device, DateTime at, CancellationToken)`, `ReserveUnlockAsync(long id, DateTime now, CancellationToken) : Task<bool>`, `ReleaseUnlockAsync(long id, CancellationToken)`, `Detach(ShortLinkEntity)`. `IPostUnitOfWork.ShortLinks`.

- [x] Bảng `short_links` (unique `ux_short_links_code`, unique có điều kiện `ux_short_links_shared_target`) và `short_link_clicks` khóa `(link_id, day, source, device)`. EF và `_init_db.sh` cho cùng schema.
- [x] Seed quyền `short_links` với đủ 4 thao tác trong `_init_db.sh`, `final_microservice.sql`. Phần link rút gọn của `_init_db.sh` chạy lại nhiều lần không lỗi.

### Task 3: Nghiệp vụ và gRPC

**Files:** Modify `post.proto`, `GrpcAuthorizationPolicy.cs`, `Post.Application/DependencyInjection.cs`, `Post.Grpc/Program.cs`, `appsettings*.json`. Create `Post.Application/Services/{ShortLinkService,ShortLinkVisitService}.cs`, hai interface, `Post.Grpc/Services/{ShortLinkGrpcServiceImpl,ShortLinkExportGrpcServiceImpl}.cs`. Test `tests/Tests/post/{short_link_test,short_link_visit_test}.cs`.

**Interfaces — Produces:** RPC `OpenShortLink`, `UnlockShortLink`, `ShareContent`, `GetShortLink`, `ListShortLinks`, `GetShortLinkStats`, `CreateShortLink`, `UpdateShortLink`, `DeleteShortLink`, `DeleteShortLinks`; `ShortLinkExportGrpcService.StreamShortLinks(ShortLinkParams) returns (stream ShortLinkRecord)`. `ShortLinkOutcome.state` ∈ `redirect | password | wrong_password | locked | not_found | disabled | expired | unavailable`, `url` chỉ có khi `redirect`. `ShortLinkUpdate` dùng trường `optional`: vắng mặt là giữ nguyên, chuỗi rỗng là xóa.

- [x] **Test mở link** cho từng dòng của bảng "Khi mở link", gồm đổi slug, bài về nháp, mã viết hoa, link có mật khẩu không trả `url`.
- [x] **Test mật khẩu**: sai, đúng, tính một lượt mở, 20 lần sai thì `locked` kể cả khi nhập đúng, hết 15 phút mở lại, 40 lần sai song song chỉ được kiểm tra 20 lần.
- [x] **Test chia sẻ**: cùng mã ở lần sau, 10 yêu cầu song song ra một mã, bài nháp bị từ chối, link đã tắt bị từ chối, xóa rồi thì ra mã mới.
- [x] **Test quản trị**: tên trùng (kể cả đã xóa) là lỗi 409, sửa từng phần, giữ/đổi/bỏ mật khẩu, không sửa được đích của link chia sẻ, lọc, tìm, phân trang hai chiều theo cả hai cách sắp, sửa không ghi đè số lượt mở, thống kê điền đủ ngày trống.

- [x] Đồng bộ link cũ và các thay đổi của link, bài viết, tác giả qua CDC → `ShortLinkKafka` → `post.ShortLinks` → `ShortLinkElsSink` → index `short-links`. Kiểm tra tìm kiếm, lọc, xuất file và xóa khỏi index trong `short_link_search_sink_test.cs` và `short_link_test.cs`.

### Task 4: Gateway và xuất file

**Files:** Modify `Gateway.Api/{GrpcDispatcher.cs,GatewayHandler.cs,appsettings.json}`, `jobs.proto`, `ExportDefinition.cs`, `IJobService.cs`, `JobService.cs`, `JobGrpcServiceImpl.cs`, compose, `.env.example`. Test `GatewayAccessMatrixTests.cs`, `GatewayRouteTests.cs`, `ContentExportStreamTests.cs`, `ExportFlowTests.cs`.

**Interfaces — Produces:** `POST /api/short-links/{code}/open` (6000 lượt/phút), `POST /api/short-links/{code}/unlock` (30), `POST /api/short-links/share` (600); `/api/admin/short-links` (GET, POST), `/{id}` (GET, PUT, DELETE), `/{id}/stats`, `/batch` (DELETE), `/export`, `/export/jobs`.

- [x] Thêm module `short_links` vào test ma trận quyền, chạy test Gateway và Jobs.

### Task 5: Mở link và chia sẻ phía Client

**Files:** Create `services/shortLink.server.ts`, `proxy.ts`, `app/s/[code]/[state]/page.tsx`, `app/s/[code]/[state]/ShortLinkNotice.tsx`, `libs/shareLink.ts`. Modify `ArticleActions.tsx`, `AuthorProfile.tsx`, hai file locale. Test `tests/Client/shortLinkVisit.test.ts`, `tests/Client/shareLink.test.ts`.

**Interfaces — Produces:** `visitShortLink(code, request) : Promise<{ state, url? }>` trả `error` khi Gateway lỗi; `shareUrl(target: { postId } | { authorId }, longUrl: string) : Promise<string>` luôn trả về một URL; `copyText(text: Promise<string>) : Promise<void>`.

- [x] **Test** trạng thái → mã HTTP; đích tự trỏ vòng về `/s/`; HEAD và tải trước không tính; lỗi, chậm quá 3 giây → link dài.

### Task 6: Trang quản trị

**Files:** Create `services/shortLinkService.ts`, `app/admin/short-links/{page.tsx,ShortLinkEditor.tsx,ShortLinkQr.tsx,shortLinks.module.css}`, `app/admin/short-links/[id]/page.tsx`. Modify `_layout/{menuItems.tsx,permissions.ts}`, `ui/workspace.ts`, `PermissionMatrix.tsx`, `ExportJobTracker.tsx`, `systemNotifications.ts`, `libs/api/normalize.ts`. Test `tests/Client/shortLinkAdmin.test.ts`, `adminMenu.test.tsx`, `adminPermissions.test.ts`.

**Interfaces — Consumes:** route của Task 4.

- [x] **Test** `normalizeShortLinkSearch`, payload tạo/sửa chỉ chứa phần thay đổi, quyền mở `/admin/short-links`.

### Task 7: Tài liệu, trợ lý và nghiệm thu

**Files:** `docs/project-map.md`, `DEPLOYMENT.md`, `Tools/Site/Help/{admin_short_links,admin_overview,admin_roles_permissions,admin_import_export,data_limits}.md`, `HelpTools.cs`, `RoleActions.cs`, `tool_selection_cases.json`.

- [x] Chạy toàn bộ test .NET và Client, `tsc`, lint, build.
- [x] Chạy Post, Auth, Gateway, Client thật trên cổng và database riêng. Mở trên trình duyệt ở cỡ máy tính và điện thoại theo phần nghiệm thu của spec.
- [x] Review toàn bộ thay đổi bằng một người đọc mới.
