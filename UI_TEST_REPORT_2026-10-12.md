# BÁO CÁO KIỂM THỬ TỔNG HỢP - CẬP NHẬT 18/10/2026

Bản rút gọn chỉ giữ trạng thái cuối và danh sách test case. Phần lịch sử chạy, môi trường, lệnh, artifact, cleanup và mô tả trùng lặp đã được loại bỏ.

## 1. Tổng quan

### 1.1 UI baseline và retest

Phạm vi gồm `813` case UI ban đầu ngày 12/10/2026 và kết quả retest đến ngày 18/10/2026.

| Suite | PASS | LỖI | BLOCKED | ACCEPTED | CHƯA RETEST | Tổng |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Public/guest | 348 | 0 | 0 | 0 | 0 | 348 |
| Reader/auth | 98 | 0 | 0 | 0 | 2 | 100 |
| Admin content | 262 | 0 | 0 | 0 | 0 | 262 |
| Admin ops/integrations | 93 | 0 | 0 | 3 | 7 | 103 |
| **Tổng** | **801** | **0** | **0** | **3** | **9** | **813** |

- `ACCEPTED`: dữ liệu đã persist đúng, kết quả search/filter có thể xuất hiện trễ do eventual consistency.
- `CHƯA RETEST`: chỉ còn các case Telegram cần tài khoản Telegram thật; clipboard hệ điều hành đã retest `PASS` ngày 17/10/2026.
- Không còn case `LỖI` trong phạm vi `813` case UI.
- Hiện không còn case `BLOCKED` trong phạm vi `813` case UI.

### 1.2 Các nhóm bổ sung đến ngày 18/10/2026

| Phạm vi | Kết quả |
| --- | --- |
| Import backend/parser/destination | **27/27 PASS** |
| Regression Auth/Post liên quan | **62/62 PASS** |
| Kiểm tra kiến trúc import/batch | **6/6 PASS** |
| Import browser UI | **17/17 PASS** |
| Import API/integration bổ sung | **11 PASS, 1 PARTIAL** |
| Import/export notification history và auto-refresh | **3/3 client unit PASS; 4/4 Jobs/Gateway integration PASS; 8/8 browser Chromium PASS; 2/2 API history case PASS** |
| CDC/Kafka/Elasticsearch taxonomy | **18/18 PASS** |
| Regression Post tập trung | **63/63 PASS** |
| Toàn bộ nhóm test Post | **120/120 PASS** |
| Dashboard thống kê toàn project | **9/9 PASS** |
| Browser UI admin categories/series/tags sau thay đổi CDC | **PARTIAL do môi trường: dữ liệu đã index PASS; Kafka còn record Avro cũ sau khi Schema Registry bị reset** |

## 2. UI - Các case đã PASS

### 2.1 Defect cũ đã sửa

Toàn bộ `46/46` defect ID, tương ứng `100/100` case lỗi cũ, đã chuyển sang `PASS`.

| Suite | ID | Phạm vi xác nhận | Kết quả |
| --- | --- | --- | --- |
| Public/guest | `PUBLIC-01..PUBLIC-05` | Responsive header, sort phổ biến, author action/social và clipboard error handling | **5/5 PASS** |
| Reader/auth | `F01..F16` | Redirect, password/session, reset, quyền admin, profile, saved/history/follow, locale, responsive và search modal | **16/16 PASS** |
| Admin content | `AC-01..AC-14` | Session/identity, publish/search, cursor, editor, comment export, slug, clipboard, mobile và modal | **14/14 PASS** |
| Admin ops/integrations | `D01..D11` | Avatar, role, profile, broadcast, permission, redirect, mobile, locale, identity, pagination và contrast | **11/11 PASS** |

### 2.2 Case từng BLOCKED đã retest PASS

| Suite | ID | Case rút gọn | Kết quả |
| --- | --- | --- | --- |
| Public | `D10-FULL` | Comment pagination với hơn 20 comment | **PASS** |
| Public | `A12-FULL` | Author post pagination với hơn 8 bài | **PASS** |
| Public | `FRESH01` | Fresh CDC/search indexing | **PASS** |
| Reader | `R063` | Filter category và reset saved/history | **PASS** |
| Reader | `R066` | Unsave trực tiếp từ saved list | **PASS** |
| Reader | `R067` | Cursor pagination saved/history | **PASS** |
| Reader | `R088` | JWT hết hạn tự nhiên và refresh session | **PASS** |
| Admin content | `AUTH-otp-expiry-attempt-limit` | OTP expiry và attempt limit | **PASS** |
| Admin content | `AUTH-returnurl-external` | Chặn external return URL | **PASS** |
| Admin content | `REG-no-avatar-fallback` | Register không avatar và fallback khi upload lỗi | **PASS** |
| Admin content | `RESET-negative-lifecycle` | Reset expiry và attempt limit | **PASS** |
| Admin content | `RESET-auto-redirect` | Auto redirect sau reset thành công | **PASS** |
| Admin content | `DASH-profile-navigation` | Điều hướng profile admin/reader | **PASS** |
| Admin content | `POST-filter-multi-author-positive` | Author và combined filters | **PASS** |
| Admin content | `POST-taxonomy-multiple-clear` | Chọn nhiều taxonomy, lưu và clear | **PASS** |
| Admin content | `EDITOR-title-link-image` | Insert heading, link và image | **PASS** |
| Admin content | `EDITOR-table-mermaid-katex` | Insert table, Mermaid và KaTeX | **PASS** |
| Admin content | `EDITOR-fullscreen-syncscroll` | Sync scroll và fullscreen | **PASS** |
| Admin content | `categories-pagination-over50` | Categories pagination trên 50 bản ghi | **PASS** |
| Admin content | `tags-pagination-over50` | Tags pagination trên 50 bản ghi | **PASS** |
| Admin content | `series-pagination-over50` | Series pagination trên 50 bản ghi | **PASS** |
| Admin content | `COMMENT-search-author-post-title` | Search comment theo author/email/post | **PASS** |
| Admin content | `COMMENT-pagination-lastpage-refresh` | Pagination và refresh sau xóa cuối trang | **PASS** |
| Admin content | `ENV-fresh-index` | Fresh indexing sau khi schema consumer hoạt động | **PASS** |
| Admin ops | `U02` | Search user và no-match | **PASS** |
| Admin ops | `U04` | Filter user theo nhiều role | **PASS** |
| Admin ops | `U05` | Combined user filters và active chips | **PASS** |
| Admin ops | `U06` | User pagination Next/Previous | **PASS** |
| Admin ops | `U09` | Từ chối duplicate username | **PASS** |
| Admin ops | `U10` | Persist thông tin user và roles sau edit | **PASS** |
| Admin ops | `R01` | Search role theo code/name | **PASS** |
| Admin ops | `R02` | Role pagination và combined filters | **PASS** |
| Admin ops | `P02` | Union effective permissions từ nhiều role | **PASS** |
| Admin ops | `B04` | Normalize/deduplicate broadcast recipients | **PASS** |
| Admin ops | `B15` | Broadcast history pagination và filters | **PASS** |
| Admin ops | `X02` | Filtered export CSV/XLSX | **PASS** |
| Admin ops | `X08` | Giữ tracking pending export qua F5 | **PASS** |
| Admin ops | `X10` | Failed export và reconnect/resubscribe | **PASS** |
| Admin ops | `S02` | Bell, menu, logout, guest gate và revoke token | **PASS** |

### 2.3 Ba lỗi cuối đã retest PASS

| Suite | ID | Phạm vi xác nhận | Kết quả |
| --- | --- | --- | --- |
| Admin content | `categories-duplicate-name-parent-invalid` | Duplicate name trả `Category name already taken`; parent không tồn tại trả `Parent category not found`; self-parent/cyclic parent tiếp tục bị từ chối | **PASS** |
| Admin content | `MEDIA-empty-boundary-error` | Upload đúng `20 MiB` qua UI/client/Gateway/Media, hiển thị `20.0 MB` và xóa được; regression Gateway + Media giữ nguyên đủ byte | **PASS** |
| Admin ops | `F03` | Có control upload avatar; nút Hủy khôi phục display name đã sửa và không persist dữ liệu nháp | **PASS** |

## 3. UI - Case lỗi hiện tại

Không còn defect ứng dụng ở trạng thái `LỖI` sau lượt retest ngày 18/10/2026.

## 4. UI - Accepted, BLOCKED và chưa retest

### 4.1 Accepted eventual consistency

| Suite | ID | Ghi chú | Kết quả |
| --- | --- | --- | --- |
| Admin ops | `U08` | User đã persist; fresh filtered search có thể chậm trong lúc chờ CDC | **ACCEPTED** |
| Admin ops | `U12` | Active state đã persist; active/inactive filter có thể cập nhật trễ | **ACCEPTED** |
| Admin ops | `R04` | Role đã persist; exact search có thể xuất hiện sau khi CDC hoàn tất | **ACCEPTED** |

### 4.2 Retest còn lại

| Suite | ID | Case | Kết quả |
| --- | --- | --- | --- |
| Public | `CLIPBOARD-OS` | Ghi/đọc clipboard native rồi bấm Chia sẻ; clipboard trả đúng URL hiện tại | **PASS** |
| Reader | `R082`, `R083` | Telegram callback và disconnect cần user Telegram thật | **CHƯA RETEST** |
| Admin ops | `T01`, `T02`, `T03`, `T04`, `T05`, `T07`, `X04` | Telegram search/lifecycle/connect/disconnect/export | **CHƯA RETEST** |

### 4.3 BLOCKED

Không còn case `BLOCKED` sau lượt retest ngày 13-14/10/2026.

## 5. Import - Các case đã PASS

### 5.1 Upload/job/template

| ID | Case rút gọn | Kết quả |
| --- | --- | --- |
| `IMP-JOB-01` | Owner scope, stream upload, hash và khóa sửa sau seal | **PASS** |
| `IMP-JOB-02` | Từ chối chunk vượt `fileSize` | **PASS** |
| `IMP-JOB-03` | GET offset, từ chối offset sai và resume offset đúng | **PASS** |
| `IMP-JOB-04` | Recovery khi file đã finalize nhưng DB/response chưa hoàn tất | **PASS** |
| `IMP-JOB-05` | Template CSV có đúng 3 dòng mẫu và parse hợp lệ | **PASS** |
| `IMP-JOB-06` | Template XLSX có đúng 3 dòng mẫu và parse hợp lệ | **PASS** |
| `IMP-JOB-07` | Chỉ một import job được gắn với một sealed upload | **PASS** |
| `IMP-JOB-08` | Atomic replace error part, không để lại `.partial` | **PASS** |
| `IMP-JOB-09` | File mixed valid/invalid vẫn persist dòng hợp lệ và tạo error report | **PASS** |

### 5.2 Parser và template data

| ID | Case rút gọn | Kết quả |
| --- | --- | --- |
| `IMP-PARSE-01` | CSV có dấu phẩy/xuống dòng và sai số cột | **PASS** |
| `IMP-PARSE-02` | XLSX template roundtrip đúng header/dữ liệu | **PASS** |
| `IMP-PARSE-03` | Pad trailing cell trống đúng cột | **PASS** |
| `IMP-PARSE-04` | Shared strings qua nhiều worksheet | **PASS** |
| `IMP-PARSE-05` | Phát hiện header trùng, lạ hoặc thiếu bắt buộc | **PASS** |
| `IMP-PARSE-06` | Template `roles` có 3 dòng hợp lệ | **PASS** |
| `IMP-PARSE-07` | Template `users` có 3 dòng hợp lệ | **PASS** |
| `IMP-PARSE-08` | Template `categories` có 3 dòng hợp lệ | **PASS** |
| `IMP-PARSE-09` | Template `series` có 3 dòng hợp lệ | **PASS** |
| `IMP-PARSE-10` | Template `tags` có 3 dòng hợp lệ | **PASS** |
| `IMP-PARSE-11` | Template `posts` có 3 dòng hợp lệ | **PASS** |
| `IMP-PARSE-12` | Từ chối checkpoint có `Progress` lệch `RowsRead` | **PASS** |

### 5.3 Import destination

| ID | Case rút gọn | Kết quả |
| --- | --- | --- |
| `IMP-AUTH-01` | Replay batch idempotent và từ chối batch conflict | **PASS** |
| `IMP-AUTH-02` | Dòng lỗi không chặn các dòng hợp lệ phía sau | **PASS** |
| `IMP-AUTH-03` | Import nhiều role trong một batch | **PASS** |
| `IMP-AUTH-04` | Import inactive user không role | **PASS** |
| `IMP-POST-01` | Category con tham chiếu parent ở dòng phía sau | **PASS** |
| `IMP-POST-02` | Batch post resolve taxonomy và persist đủ quan hệ | **PASS** |

### 5.4 Kiểm tra bổ sung

| Nhóm | Kết quả |
| --- | --- |
| Regression Auth/Post liên quan | **62/62 PASS** |
| gRPC service không truy cập trực tiếp EF Core/`DbContext` | **PASS** |
| Application Service xử lý nghiệp vụ và preload theo batch | **PASS** |
| Resolve entity/reference trong bộ nhớ, không query từng dòng | **PASS** |
| Gom entity mới bằng `AddRangeAsync` | **PASS** |
| Một transaction và một `SaveChangesAsync` cho mỗi batch tối đa 500 dòng | **PASS** |

## 6. Import - Browser UI

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `UI-IMP-01` | P0 | Import trên đủ 6 trang với user có/không có quyền | **PASS** — admin thấy nút ở `6/6` trang; user read-only thấy `0/6` nút. |
| `UI-IMP-02` | P0 | Tải CSV template của đủ 6 resource | **PASS** — tải đủ `6/6` file CSV bằng Chromium. |
| `UI-IMP-03` | P0 | Tải và mở XLSX template của đủ 6 resource | **PASS** — tải đủ `6/6`, workbook/ZIP hợp lệ và có worksheet. |
| `UI-IMP-04` | P0 | Import template mẫu roles/users/categories/series/tags | **PASS** — mỗi resource đọc 3 dòng, tạo 3, lỗi 0. |
| `UI-IMP-05` | P0 | Import user mẫu rồi import post mẫu | **PASS** — users tạo 3 trước; posts tiếp tục tạo 3, lỗi 0. |
| `UI-IMP-06` | P0 | File sai extension, zero-byte, quá size, sai header hoặc thiếu field | **PASS** — `.txt`, `0 byte`, `2 GiB + 1` bị `400`; header sai làm job fail; thiếu field tạo error report theo dòng. |
| `UI-IMP-07` | P0 | Boundary chunk `<8 MiB`, `=8 MiB`, `>8 MiB`, bội số và chunk lẻ | **PASS** — lần lượt gửi `[8 MiB-1]`, `[8 MiB]`, `[8 MiB,123]`, `[8 MiB,8 MiB]` với offset đúng. |
| `UI-IMP-08` | P0 | Mất mạng giữa chunk và resume theo offset đã persist | **PASS** — chunk 2 bị ngắt, client GET offset `8 MiB` rồi gửi lại đúng phần còn lại. |
| `UI-IMP-09` | P0 | F5/reopen modal, resume cùng file và tách session cho file khác | **PASS** — F5 giữ upload `52`; file khác tạo upload `53`; chọn lại file cũ resume từ `8 MiB` không tạo upload mới. |
| `UI-IMP-10` | P1 | Server ghi chunk xong nhưng response bị mất | **PASS** — GET recovery thấy trạng thái `Uploaded`, không gửi trùng chunk đã persist. |
| `UI-IMP-11` | P1 | File finalize nhưng seal/DB response bị gián đoạn | **PASS** — GET recovery thấy `Sealed`, không seal lại và vẫn tạo job. |
| `UI-IMP-12` | P1 | Access token hết hạn giữa chunk hoặc trước seal | **PASS** — seal trả `401`, client refresh token rồi retry với bearer token mới. |
| `UI-IMP-13` | P1 | Recover 409/5xx/network và dừng sau retry limit | **PASS** — recover được một lỗi `409`, `500` và network; lỗi `500` liên tục dừng sau 6 lần gửi, tương ứng 5 retry. |
| `UI-IMP-14` | P0 | WebSocket tracker qua navigate/F5/reconnect/restart Jobs | **PASS** — giữ tracker qua navigate/F5; socket cũ đóng khi restart Jobs, socket mới authenticate/watch và nhận lại snapshot job. |
| `UI-IMP-15` | P0 | Mixed valid/error rows và tải error report | **PASS** — 2 dòng: tạo 1, lỗi 1; tải được `roles-import-errors-11.csv`. |
| `UI-IMP-16` | P1 | Ownership, double-click Import và concurrent create job | **PASS** — double-click chỉ tạo một chuỗi request; hai create-job đồng thời và lần retry đều trả `200`, cùng job ID; user khác nhận `404`. |
| `UI-IMP-17` | P2 | Modal/tracker ở 320/390 px và overlay sau cancel | **PASS** — modal vừa viewport, mask biến mất và mở lại được; tracker có overflow trái/phải bằng `0` ở cả `320x800` và `390x800`. |


### 6.1 Notification center, lịch sử import/export và auto-refresh

Các case dưới đây được bổ sung ngày 17/10/2026 cho phần notification center và API lịch sử mới. Ngày 18/10/2026 đã retest UI bằng Chromium thật; backend API và Jobs WebSocket trong browser harness được intercept/mock vì local full-stack không chạy. Hai case API vẫn giữ trạng thái chưa retest live HTTP.

#### Unit test service

| ID | Lớp | Case | Kết quả |
| --- | --- | --- | --- |
| `UNIT-NOTI-01` | Client service | Gọi `GET /api/jobs/history?limit=12`, map export hoàn tất và import có dòng lỗi | **PASS** |
| `UNIT-NOTI-02` | Client service | Map đúng `pending`, `processing`, `error` và không bật tải file khi file chưa sẵn sàng | **PASS** |
| `UNIT-NOTI-03` | Client event | Phát `SYSTEM_NOTIFICATION_EVENT` kèm trạng thái mới để notification center tải lại lịch sử | **PASS** |
| `UNIT-NOTI-04` | Jobs service | Từ chối `ListTransfersAsync` khi request chưa xác thực | **PASS** |
| `UNIT-NOTI-05` | Jobs service | Chỉ trả job thuộc owner hiện tại, đúng quyền resource, đúng thứ tự; bỏ broadcast và metadata lỗi | **PASS** |
| `UNIT-NOTI-06` | Jobs service | Clamp `limit` lớn về tối đa 50 bản ghi | **PASS** |

Kết quả tự động:

- `bun test tests/Client/systemNotifications.test.ts` — **3 PASS, 0 FAIL, 10 assertions**.
- `dotnet test ... --filter FullyQualifiedName~TransferJobHistoryTests` — **4 PASS, 0 FAIL** ngày 18/10/2026 sau khi thêm `NO_PROXY=localhost,127.0.0.1,::1,els.internal,postgres.internal`; lỗi kết nối `127.0.0.1:9` trước đó là do proxy của môi trường test, không phải defect ứng dụng.
- `node output/playwright/ui-notification-browser.cjs` — **8/8 UI-NOTI PASS** trên Chromium thật; `17` request history, download export/error-report hoạt động, revalidate đủ `roles/users/posts/categories/series/tags`.
- `bun run lint` — **0 error, 26 warning** có sẵn ở các file khác.
- `bun run build` — **PASS** production build, TypeScript và 48 static pages hoàn tất.

#### Browser UI và API

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `UI-NOTI-01` | P0 | Mở chuông thông báo tải 20 job import/export gần nhất từ API, đúng thứ tự mới nhất | **PASS** — Chromium thật, history API mock trả 20 item theo thứ tự mới nhất. |
| `UI-NOTI-02` | P0 | Hoàn tất export khi đang ở cùng trang hoặc đã điều hướng: chuông có badge, animation và item thành công | **PASS** — completion event làm refresh history, hiện badge/pulse và item success. |
| `UI-NOTI-03` | P0 | Bấm **Tải lại** tại item export đã hoàn tất và tải được đúng file sau khi F5 hoặc đăng nhập trên trình duyệt khác | **PASS** — download được `/api/jobs/901/download` và `/api/jobs/905/download`, kể cả sau reload/context mới. |
| `UI-NOTI-04` | P0 | Import hoàn tất có item thành công; import mixed rows có cảnh báo và nút **Tải lỗi** hoạt động | **PASS** — mixed import hiện warning và gọi `/api/imports/jobs/902/errors`. |
| `UI-NOTI-05` | P0 | Import hoàn tất trên `roles/users/posts/categories/series/tags` tự revalidate đúng bảng đang mở, không cần bấm làm mới | **PASS** — validate đủ 6 resource sau khi sửa SWR key của `users` và `posts`. |
| `UI-NOTI-06` | P1 | Import thất bại không revalidate dữ liệu như thành công nhưng vẫn cập nhật thông báo lỗi | **PASS** — notification lỗi cập nhật, resource hiện tại không bị revalidate như success. |
| `UI-NOTI-07` | P1 | Lịch sử không phụ thuộc `localStorage`: xóa storage/F5/đổi Chromium context vẫn đọc lại cùng lịch sử từ API | **PASS** — reload và Chromium context mới đều phục hồi history từ API. |
| `UI-NOTI-08` | P1 | Notification center responsive ở 320/390/768/1440, light/dark, danh sách dài có scroll và không tràn ngang | **PASS** — light/dark đều pass; 320px sau fix: popover `296px`, left `12px`, document scroll `320px`, không overflow ngang. |
| `API-NOTI-01` | P0 | `GET /api/jobs/history` chỉ trả job Import/Export thuộc `RequestedBy` hiện tại; user khác không thấy lịch sử | **PASS** — Gateway/Jobs integration xác nhận owner scope, resource permission và user khác không thấy lịch sử. |
| `API-NOTI-02` | P1 | `limit` mặc định 20, clamp trong khoảng 1..50; metadata legacy lỗi bị bỏ qua mà response lịch sử vẫn thành công | **PASS** — integration xác nhận default `20`, clamp `50`, bỏ metadata malformed và tiếp tục quét bản ghi cũ hơn để lấp đủ limit. |

Lỗi thực tế phát hiện và đã sửa trong lượt retest 18/10/2026:

- Notification popover tràn viewport ở `320px`: sửa root `.system-notification-popover` giới hạn theo `100vw - 24px` và anchor `left: 12px` trên mobile.
- Import success revalidate sai SWR key: `users` đổi từ `/api/users` sang `/api/auth/users`, `posts` đổi từ `/api/posts` sang `/api/admin/posts`.
- Jobs history phân trang sai khi các row đầu batch bị loại bởi permission hoặc metadata malformed: service trước đây `Take(limit)` rồi mới filter nên có thể trả thiếu item dù còn row hợp lệ phía sau. Đã đổi repository sang keyset `(CreatedAt, Id)` và service quét batch `50` đến khi đủ requested limit hoặc hết dữ liệu; `TransferJobHistoryTests` **4/4 PASS**.

Artifact browser: `output/playwright/UI-NOTI-08-320.png`, `output/playwright/UI-NOTI-08-1440.png`; harness: `output/playwright/ui-notification-browser.cjs`.
## 7. Import - API/integration bổ sung

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `API-IMP-01` | P1 | `Upload-Offset` thiếu, rỗng, âm, chữ, overflow hoặc nhiều giá trị | **PASS** — cả `6/6` biến thể sai đều trả `400`. |
| `API-IMP-02` | P1 | Chunk rỗng, unknown length và stream bị hủy giữa chừng | **PASS** — `4/4` tình huống giữ đúng offset/file sau request rỗng, chunked stream và client abort. |
| `API-IMP-03` | P1 | Seal khi thiếu byte hoặc mất file partial | **PASS** — thiếu byte trả `400`; mất partial trả `404`. |
| `API-IMP-04` | P1 | Hai PUT đồng thời vào cùng upload | **PASS** — hai request trả `[200,409]`, không còn lỗi `500` và file/offset giữ đúng. |
| `API-IMP-05` | P1 | Corruption do size/progress DB lệch file thực | **PASS** — reconcile DB/file mismatch và phát hiện file vượt declared size. |
| `API-IMP-06` | P1 | Ownership/permission cho toàn bộ endpoint import | **PASS** — authentication, permission và owner scope đúng trên create/get/put/seal/job/template/error. |
| `API-IMP-07` | P1 | Resume sau restart Jobs hoặc chuyển replica | **PASS** — upload tiếp tục đúng offset sau restart Jobs. |
| `API-IMP-08` | P2 | Cleanup upload bỏ dở và pending client mapping bị stale | **PASS** — cleanup xóa upload quá hạn chưa gắn job cùng file partial/final; client loại pending mapping stale. |
| `API-IMP-09` | P1 | Upload ID vượt `Int32` và boundary `Number.MAX_SAFE_INTEGER` | **PASS** — DB/domain tiếp tục dùng `BIGINT/long`; API và client dùng decimal string nên giữ chính xác ID lớn, backend parse chặt về `long`. |
| `API-IMP-10` | P1 | CORS preflight và reverse proxy/body-size limit | **PARTIAL** — preflight localhost PASS và origin lạ bị chặn; chưa có topology reverse proxy triển khai để test body-size limit. |
| `API-IMP-11` | P2 | CSV/XLSX endpoint cho đủ 6 resource, tổng 12 tổ hợp | **PASS** — `12/12` response tải được, đúng content type/disposition và file hợp lệ. |
| `API-IMP-12` | P1 | Response tạo job bị mất rồi retry cùng sealed upload | **PASS** — hai request đồng thời và retry đều trả `200`, cùng job ID `20`. |

## 8. CDC/Kafka/Elasticsearch taxonomy - Các case đã PASS

| ID | Lớp kiểm tra | Case rút gọn | Kết quả |
| --- | --- | --- | --- |
| `ELS-CDC-01` | CDC parser | Category update và tombstone khi soft-delete | **PASS** |
| `ELS-CDC-02` | CDC parser | Tag create/update đủ dữ liệu | **PASS** |
| `ELS-CDC-03` | CDC parser | Series update và tombstone khi hard-delete | **PASS** |
| `ELS-CDC-04` | CDC parser | Bỏ qua Kafka message có value null | **PASS** |
| `ELS-AGG-01` | Aggregate | Giữ đúng action, update list, parent và cover media ID | **PASS** |
| `ELS-AGG-02` | Aggregate | Đổi tên parent cập nhật `ParentName` của category con | **PASS** |
| `ELS-AGG-03` | Aggregate | Soft-delete parent phát tombstone và clear `ParentName` | **PASS** |
| `ELS-INIT-01` | Initial load | Active phát `Init`, soft-deleted phát tombstone | **PASS** |
| `ELS-SINK-01` | Elasticsearch sink | Category bulk index/search/scroll/refresh/tombstone | **PASS** |
| `ELS-SINK-02` | Elasticsearch sink | Tag bulk index và tombstone | **PASS** |
| `ELS-SINK-03` | Elasticsearch sink | Series bulk index và tombstone | **PASS** |
| `ELS-SEARCH-01` | Application flow | Category search/filter và hydrate parent | **PASS** |
| `ELS-SEARCH-02` | Application flow | Tag search/filter và cursor hai chiều | **PASS** |
| `ELS-SEARCH-03` | Application flow | Series search/filter và hydrate `CoverMediaName` | **PASS** |
| `ELS-SEARCH-04` | Regression | List không filter vẫn dùng PostgreSQL và giữ sort/cursor | **PASS** |
| `ELS-EXPORT-01` | gRPC export | Category export theo search và parent hiện hành | **PASS** |
| `ELS-EXPORT-02` | gRPC export | Tag export chỉ trả document khớp | **PASS** |
| `ELS-EXPORT-03` | gRPC export | Series export và resolve `CoverMediaName` | **PASS** |

### Browser UI retest ngày 17/10/2026

| Phạm vi | Kết quả |
| --- | --- |
| Dữ liệu đã có trong Elasticsearch: categories `Công nghệ`, series `Công nghệ`, tags `Docker` | **PASS** — API search + active filter trả lần lượt `4/3/2` document; UI hiển thị và CSV export có dữ liệu đúng. |
| Taxonomy vừa import: categories/series/tags với search `sample`, inactive filter | **PARTIAL do môi trường** — PostgreSQL/UI list có `3/3/3` dòng nhưng consumer bị kẹt tại record Kafka cũ tham chiếu schema ID đã mất/tái sử dụng sau khi Schema Registry bị reset. |
| **Kết luận** | **PARTIAL do dữ liệu hạ tầng local** — search/export và `18/18` regression đều PASS; cần recreate sạch Kafka + Schema Registry cùng lúc, không sửa consumer để bỏ qua lỗi schema thật. |

## 9. Dashboard thống kê toàn project

| ID | Case rút gọn | Kết quả |
| --- | --- | --- |
| `ADM-DASH-01` | Tải 5 nguồn content, identity, media, notifications, broadcasts | **PASS** |
| `ADM-DASH-02` | 8 KPI và các khối thống kê chuyên biệt hiển thị đúng | **PASS** |
| `ADM-DASH-03` | Đổi kỳ 14/30/90 ngày gọi lại đủ 5 API | **PASS** |
| `ADM-DASH-04` | Làm mới gọi lại nguồn đang được phép | **PASS** |
| `ADM-DASH-05` | Health nguồn phản ánh ready và partial failure | **PASS** |
| `ADM-DASH-06` | Quick links đủ nghiệp vụ và lọc theo quyền | **PASS** |
| `ADM-DASH-07` | Chuyển VI/EN cập nhật nội dung dashboard | **PASS** |
| `ADM-DASH-08` | Light/dark giữ đủ nội dung và độ tương phản | **PASS** |
| `ADM-DASH-09` | Responsive 320/390/768/1440 không tràn ngang | **PASS** |

## 10. Bằng chứng và cleanup ngày 17/10/2026

- Artifact chính: `output/playwright/import-retest-2026-10-17/` và `output/playwright/fix-retest-2026-10-17/`.
- API fix retest: `api-runtime-results.json`; responsive tracker: `tracker-responsive-results.json`; boundary media: `boundary-20mib.pdf`.
- API/integration đợt đầu: `api-import-results.json`; UI: các file `ui-*.raw.txt`, CSV/XLSX tải xuống và screenshot `UI-*.png`.
- Đã cleanup toàn bộ fixture QA của lượt chạy: `24` import upload, `16` job, dữ liệu sample Auth/Post, tài khoản read-only và `33` file runtime; không giữ dữ liệu test trong database.
- Lượt fix retest đã cleanup thêm upload `63..66`, job `20/22` và `4` file runtime; query xác nhận còn `0` record fixture tương ứng.
- Chỉ còn `9` case Telegram chưa retest vì cần tài khoản Telegram thật và callback ngoài môi trường local.

## 11. Reporting Dashboard / Reporting DB - cập nhật 18/10/2026

Phạm vi này bám theo `docs/reporting-dashboard-plan.md` và runbook `docs/reporting-dashboard-rebuild.md` sau khi kiến trúc được giản lược. Reporting chỉ mirror enriched Kafka records vào 12 bảng report bằng shared `KafkaSink`, generic repository và một lần `SaveChangesAsync` cho mỗi batch. Đã loại bỏ source offset metadata, projection checkpoint, runtime rebuild state, reducer và custom projection telemetry. Lượt retest 18/10/2026 có sửa shared `KafkaSink` để commit đúng offset kế tiếp và `Close()` consumer khi dừng.

`PASS (CODE AUDIT)` chỉ nghĩa là implementation/config đã được đối chiếu. Các case ghi `PASS LIVE` đã chạy với PostgreSQL thật và/hoặc Kafka + Schema Registry local; các case exact enriched-topic/rebuild còn thiếu dữ liệu live vẫn giữ `CHƯA RETEST`.

### 11.1 Foundation, schema và deploy

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `RPT-01-BOOT-01` | P0 | Reporting có đủ Domain/Application/Infrastructure/Grpc và build độc lập | **PASS** — `0 warning / 0 error`. |
| `RPT-01-BOOT-02` | P0 | Clean PostgreSQL bootstrap tạo database `reporting` trước khi migrate | **PASS (CODE AUDIT)** — `_init_db.sh` và compose đã khai báo DB. |
| `RPT-01-BOOT-03` | P0 | Reporting boot trên PostgreSQL rỗng, apply migration rồi mở gRPC | **PASS LIVE** — test tạo database PostgreSQL mới, host Reporting apply migration và phục vụ health/gRPC. |
| `RPT-01-BOOT-04` | P1 | `Worker=false` không đăng ký 12 Kafka consumers | **PASS (CODE AUDIT)** |
| `RPT-02-SCHEMA-01` | P0 | Migration có đúng 12 bảng mirror user/role/post/comment/post-view/category/tag/series/media/newsletter/telegram/broadcast | **PASS (CODE AUDIT)** |
| `RPT-02-SCHEMA-02` | P0 | Không còn bảng/column `report_projection_offsets`, `report_runtime_state`, `source_partition`, `source_offset` | **PASS (CODE AUDIT)** |
| `RPT-02-SCHEMA-03` | P1 | Mỗi mirror entity có primary key `long Id`, `ValueGenerated.Never` | **PASS** — EF model test. |
| `RPT-02-SCHEMA-04` | P1 | Đủ index phục vụ 5 dashboard trong EF model | **PASS** — EF model test. |
| `RPT-02-SCHEMA-05` | P1 | PK/index/migration apply đúng trên PostgreSQL thật | **PASS LIVE** — đủ `12` bảng `report_*`, `12` PK và dashboard indexes sau migration. |
| `RPT-02-INDEX-01` | P1 | `EXPLAIN` period/top/recent queries dùng index phù hợp | **PASS LIVE** — PostgreSQL `EXPLAIN` với `enable_seqscan=off` xác nhận planner chọn index kỳ vọng. |
| `RPT-DEPLOY-01` | P0 | GitLab build/push image `reporting` trên tag production | **PASS (CODE AUDIT)** |
| `RPT-DEPLOY-02` | P0 | Production compose pull/start `reporting-service` và Gateway có địa chỉ Reporting | **PASS (CODE AUDIT)** |
| `RPT-DEPLOY-03` | P1 | Reporting không cần env/config riêng cho consumer-group suffix | **PASS (CODE AUDIT)** — đã xóa `ReportingOptions`, `REPORTING_CONSUMER_GROUP_SUFFIX` và compose mapping tương ứng. |
| `RPT-DEPLOY-04` | P0 | `docker compose config` với production override hợp lệ | **PASS** — production override render `config --quiet` thành công bằng env synthetic chỉ dùng cho interpolation, không dùng secret thật. |

### 11.2 Enriched source và schema compatibility

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `AUTH-01-01` | P0 | `auth.Users` chứa `IsEmailConfirmed` | **PASS (CODE AUDIT)** |
| `AUTH-01-02` | P0 | `auth.Users` chứa `LastLoginAt` nullable | **PASS (CODE AUDIT)** |
| `AUTH-01-03` | P1 | User record schema cũ thiếu hai field mới dùng default `false/null` | **PASS** — typed Avro old-writer decode test. |
| `AUTH-02-01` | P0 | `auth.Roles` chứa `GrantAllPermissions` | **PASS (CODE AUDIT)** |
| `AUTH-02-02` | P1 | Role record schema cũ thiếu field mới dùng default `false` | **PASS** — typed Avro old-writer decode test. |
| `AUTH-02-03` | P1 | Role CDC update nhận diện thay đổi `GrantAllPermissions` | **PASS** — `role_kafka_test` 1/1. |
| `POST-01-01` | P0 | Debezium include `public.comments` và `public.post_views` | **PASS (CODE AUDIT)** |
| `POST-01-02` | P0 | `post.Comments` map đủ Id/PostId/Status/CreatedAt/UpdatedAt/ActionType | **PASS** |
| `POST-01-03` | P0 | Comment hard/soft delete phát tombstone | **PASS** |
| `POST-01-04` | P0 | Comment cùng batch `delete -> restore`, event cuối active thắng | **PASS** |
| `POST-01-05` | P0 | Comment cùng batch `restore -> delete`, event cuối delete thắng | **PASS** — `comment_kafka_test` 5/5. |
| `POST-02-01` | P0 | `post.Views` map create/update/delete đúng | **PASS** — `post_view_kafka_test` 4/4. |
| `POST-02-02` | P1 | Post schema cũ thiếu `AllTagIds/AllSeriesIds` fallback direct IDs | **PASS** — typed Avro old-writer decode + consumer fallback test. |
| `MEDIA-01-01` | P0 | Debezium include `public.media_files` | **PASS (CODE AUDIT)** |
| `MEDIA-02-01` | P0 | `media.Files` map Id/MimeType/FileSize/AltText/CreatedAt/ActionType | **PASS** |
| `MEDIA-02-02` | P0 | Media hard/soft delete phát tombstone | **PASS** |
| `MEDIA-02-03` | P0 | Media cùng batch `delete -> restore`, event cuối active thắng | **PASS** |
| `MEDIA-02-04` | P0 | Media cùng batch `restore -> delete`, event cuối delete thắng | **PASS** — `media_file_kafka_test` 5/5. |
| `JOBS-01-01` | P0 | `jobs.BroadcastJobs` chứa `Succeeded/Failed` từ `ResultJson` | **PASS** |
| `JOBS-01-02` | P1 | Result JSON valid/null/empty/invalid map an toàn | **PASS** — `BroadcastJobSearchMappingTests` 4/4. |
| `JOBS-01-03` | P1 | Broadcast schema cũ thiếu result count dùng default `0/0` | **PASS** — typed Avro old-writer decode test. |

Nhóm enriched-source thuần đã được chạy độc lập: **23/23 PASS**, gồm Role `1`, Comment `5`, PostView `4`, Media `5`, Jobs mapping `4`, Reporting compatibility `4`.

### 11.3 Kafka mirror và persistence

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `RPT-MIRROR-01` | P0 | Value message mới insert một row | **PASS** |
| `RPT-MIRROR-02` | P0 | Value message cùng ID cập nhật row hiện có | **PASS** |
| `RPT-MIRROR-03` | P0 | Tombstone xóa row theo `EntityKey.Id` | **PASS** |
| `RPT-MIRROR-04` | P0 | Cùng batch `create -> delete -> create` áp dụng tuần tự, value cuối thắng | **PASS** |
| `RPT-MIRROR-05` | P0 | Row đã tồn tại: `delete -> create` khôi phục đúng value cuối | **PASS** |
| `RPT-MIRROR-06` | P0 | Row mới: `create -> update -> delete` kết thúc đã xóa | **PASS** |
| `RPT-MIRROR-07` | P0 | Replay cùng value không tạo duplicate | **PASS** — `reporting_mirror_service_test` tổng `10/10`. |
| `RPT-MIRROR-08` | P0 | Mỗi batch gọi `SaveChangesAsync` sau khi áp dụng hết message | **PASS (CODE AUDIT)** |
| `RPT-MIRROR-09` | P0 | DB write lỗi làm `ConsumeAsync` fail nên shared Kafka sink không commit batch | **PASS LIVE** — Kafka + Schema Registry + PostgreSQL thật; ép `DbUpdateException`, group offset không advance và row không được persist. |
| `RPT-MIRROR-10` | P0 | Tombstone cho ID không tồn tại là no-op và batch tiếp tục | **PASS** |
| `RPT-MIRROR-11` | P1 | Nhiều entity ID trong cùng batch upsert/delete độc lập | **PASS** |
| `RPT-MIRROR-12` | P0 | Restart consumer tiếp tục từ committed Kafka offset | **PASS LIVE sau fix** — isolated topic/group xác nhận restart chỉ consume message mới; phát hiện và sửa shared sink trước đây commit current offset thay vì next offset. |
| `RPT-MIRROR-13` | P1 | Batch thành công clear EF change tracker của long-lived Kafka scope | **PASS** — regression test. |
| `RPT-CONSUMER-01` | P0 | Cả 12 consumer kế thừa trực tiếp shared `KafkaSink<EntityKey, TAvro>` | **PASS (CODE AUDIT)** |
| `RPT-CONSUMER-02` | P0 | Consumer chỉ chọn topic, map typed Avro trực tiếp sang entity và gọi `ReportingMirrorService<TEntity>` | **PASS (CODE AUDIT)** |
| `RPT-CONSUMER-03` | P0 | Shared Kafka contract/config không bị thay đổi ngoài bugfix lifecycle/offset | **PASS** — `KafkaOption`/`SinkJob` giữ nguyên; `KafkaSink` chỉ sửa commit next offset theo partition và graceful `Close()`, regression liên quan **20/20 PASS**. |
| `RPT-CONSUMER-04` | P0 | Consumer group dùng trực tiếp tên sink, không thêm `ReportingOptions` hoặc option vào shared Kafka library | **PASS (CODE AUDIT)** |

Thiết kế dựa vào thứ tự message trong Kafka partition và committed consumer offset. Không còn reducer/checkpoint/source-offset conditional write; vì vậy các case stale offset nhân tạo của thiết kế cũ đã được loại khỏi suite.

### 11.4 Entity consumers

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `RPT-05-01` | P0 | Auth user upsert + tombstone vào `report_users` | **CHƯA RETEST LIVE** |
| `RPT-05-02` | P0 | Auth role upsert + tombstone vào `report_roles` | **CHƯA RETEST LIVE** |
| `RPT-05-03` | P1 | Auth typed consumer giữ role IDs/codes/names và nullable login | **PASS** — typed projection test. |
| `RPT-06-01` | P0 | Post upsert + tombstone vào `report_posts` | **CHƯA RETEST LIVE** |
| `RPT-06-02` | P0 | Comment upsert + tombstone vào `report_comments` | **CHƯA RETEST LIVE** |
| `RPT-06-03` | P0 | Post view upsert + tombstone vào `report_post_views` | **CHƯA RETEST LIVE** |
| `RPT-06-04` | P0 | Category/Tag/Series upsert + tombstone | **CHƯA RETEST LIVE** |
| `RPT-07-01` | P0 | Newsletter upsert + tombstone | **CHƯA RETEST LIVE** |
| `RPT-07-02` | P0 | Telegram upsert + tombstone, linked UserId nullable | **CHƯA RETEST LIVE** |
| `RPT-08-01` | P0 | Broadcast upsert + tombstone, result counts đúng | **CHƯA RETEST LIVE** |
| `RPT-09-01` | P0 | Media upsert + tombstone, alt text nullable | **CHƯA RETEST LIVE** |

Các case entity exact-live ở trên chưa được nâng trạng thái vì broker local hiện không có 12 enriched topics tương ứng. Mapping typed của 12 consumer vẫn PASS ở component suite; shared Kafka/Avro/Schema Registry/PostgreSQL transport đã PASS live bằng isolated `Role` topic/group để không làm thay đổi production-like consumer offsets.

### 11.5 Dashboard query parity

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `RPT-10-01` | P0 | Identity user totals/active/inactive/confirmed/new/logged-in | **PASS** |
| `RPT-10-02` | P0 | Identity role totals/active/system/privileged | **PASS** |
| `RPT-10-03` | P0 | Top roles không double-count duplicate RoleId | **PASS** |
| `RPT-10-04` | P1 | Malformed/empty RoleIds JSON không làm query fail | **PASS** |
| `RPT-10-05` | P0 | Permission matrix users-only và roles-only không leak metric | **PASS** |
| `RPT-10-06` | P1 | Default/clamp và daily zero-fill | **PASS** — Identity **7/7**. |
| `RPT-11-01` | P0 | Content post status/featured/period/views/saves/reading time | **PASS** |
| `RPT-11-02` | P0 | Comment status counts | **PASS** |
| `RPT-11-03` | P0 | Top posts sort view, save và publish/create time | **PASS** |
| `RPT-11-04` | P0 | Category/tag/series totals, active và top usage | **PASS** |
| `RPT-11-05` | P0 | Permission matrix 5 content resource không leak metric | **PASS** |
| `RPT-11-06` | P1 | Daily zero-fill, malformed taxonomy JSON, duplicate IDs, default/clamp | **PASS** |
| `RPT-11-07` | P1 | Token đã cancel dừng trước query; live DB I/O cancellation | **PASS LIVE** — deterministic content test giữ nguyên và Npgsql `SELECT pg_sleep(5)` bị cancellation token hủy đúng trên PostgreSQL thật. |
| `RPT-12-01` | P0 | Media totals/bytes/MIME groups/period/missing alt | **PASS** |
| `RPT-12-02` | P1 | Top MIME, daily activity, permission và default/clamp | **PASS** — Media **6/6**. |
| `RPT-13-01` | P0 | Newsletter/Telegram totals, active, linked và period | **PASS** |
| `RPT-13-02` | P0 | Active audience, daily zero-fill, permission và clamp | **PASS** — Notification **6/6**. |
| `RPT-14-01` | P0 | Broadcast status/scheduled/period/recipient result | **PASS** |
| `RPT-14-02` | P1 | Channel stats, daily activity, recent sort/status, permission và clamp | **PASS** — Broadcast **7/7**. |
| `RPT-14-03` | P1 | Cả 5 dashboard query dùng `IReportingUnitOfWork`, không generic `TReportingDbContext`, không inject `DbContext` trực tiếp và không còn `ReportingContentDashboardQuerySource` | **PASS (CODE AUDIT)** |

Dashboard query tổng: **43/43 PASS** bằng EF InMemory, không cần Kafka/PostgreSQL/Elasticsearch.

### 11.6 Reporting gRPC và Gateway cutover

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `RPT-15-01` | P0 | Năm RPC Identity/Content/Media/Notification/Broadcast giữ response shape dashboard | **PASS (CODE AUDIT)** |
| `RPT-15-02` | P1 | ServiceResult failure/forbidden map đúng gRPC contract | **PASS LIVE** — Reporting gRPC với JWT hợp lệ nhưng thiếu `media:1` trả protobuf `result` status `403`, code `forbidden`, message đúng. |
| `GW-01-01` | P0 | Năm route `/api/admin/dashboard/*` đều trỏ tới Reporting | **PASS** — Gateway route suite. |
| `GW-01-02` | P1 | Query `days/topLimit/recentLimit` map đúng protobuf request | **PASS** |
| `GW-01-03` | P0 | JWT/current-user permissions forward sang Reporting | **PASS** — Gateway → Reporting TestServer end-to-end xác nhận permission trong JWT đến dashboard đúng và không leak role permission. |
| `GW-01-04` | P0 | Reporting unavailable trả partial failure, không gọi database service cũ | **PASS** — Gateway route tới endpoint Reporting không khả dụng trả HTTP `503`. |

### 11.7 Manual rebuild

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `RPT-16-01` | P0 | Runbook yêu cầu dừng Reporting trước khi clear/recreate DB | **PASS (CODE AUDIT)** |
| `RPT-16-02` | P0 | Mỗi rebuild reset/delete offset của Reporting consumer groups trước khi restart | **PASS (CODE AUDIT)** |
| `RPT-16-03` | P0 | Consumer sau reset/delete group dùng `AutoOffsetReset=Earliest` và replay retained enriched topics | **PASS LIVE (isolated)** — fresh group, tương đương group chưa có committed offset sau delete, consume được Avro record đã produce trước khi consumer start nhờ `Earliest`. |
| `RPT-16-04` | P0 | Restart bình thường tiếp tục committed offsets, không clear DB | **PASS LIVE sau fix** — cùng isolated group restart và chỉ nhận record sau committed offset; DB giữ row trước đó. |
| `RPT-16-05` | P0 | Clear DB nhưng không reset/delete offset được runbook cảnh báo là sai quy trình | **PASS (CODE AUDIT)** |
| `RPT-16-06` | P0 | Historical compatible Avro record thiếu field mới deserialize vào generated typed record với default đúng | **PASS** — 5/5 old-writer decode tests. |
| `RPT-16-07` | P0 | Kafka retention/compaction còn đủ current state trước rebuild | **CHƯA RETEST** — broker local ngày 18/10 chỉ có CDC source topics, chưa có 12 enriched topics để đánh giá retained current state. |
| `RPT-16-08` | P0 | Replay catch up live và 5 dashboard đối chiếu đúng sau rebuild | **CHƯA RETEST LIVE** — không chạy destructive reset/rebuild khi broker local chưa có bộ enriched topics đầy đủ. |

Không còn `RebuildOnStart`, source `SinkInitializationSuffix`, auto truncate, checkpoint table hoặc runtime generation history.

### 11.8 Health và observability

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `RPT-OPS-READY-DB-01` | P1 | Reporting DB health probe healthy khi connect được | **PASS** |
| `RPT-OPS-READY-DB-02` | P1 | Reporting DB health probe unhealthy khi connect lỗi | **PASS** — health check **2/2**. |
| `RPT-OPS-READY-01` | P1 | `/health/ready` phản ánh DB trên service thật | **PASS LIVE** — Reporting host trên PostgreSQL thật trả overall healthy và `reporting-db` healthy. |
| `RPT-OPS-LOG-01` | P1 | Shared Kafka/service logging và OpenTelemetry vẫn hoạt động | **CHƯA RETEST LIVE** |

Custom meter `Reporting.Projection` và các metric reducer/checkpoint cũ đã bị xóa để giữ luồng mirror đơn giản. Nếu cần consumer lag, dùng Kafka consumer-group monitoring ở tầng vận hành.

### 11.9 Bằng chứng automated test hiện tại

- `dotnet build src/Services/Reporting/Reporting.Grpc/Reporting.Grpc.csproj --no-restore -m:1 -p:BuildInParallel=false -p:UseSharedCompilation=false`: **PASS**, `0 warning / 0 error`.
- `dotnet build App.slnx --no-restore -m:1 -p:BuildInParallel=false -p:UseSharedCompilation=false`: **PASS**, `0 error`; chỉ còn `8` advisory `NU1902/NU1903` có sẵn từ `System.Security.Cryptography.Pkcs 10.0.0`.
- `dotnet test tests/Reporting.Tests/Reporting.Tests.csproj ...`: **88/88 PASS**, gồm dashboard `43`, typed projection `12`, Avro schema/compatibility `18`, mirror service `10`, EF model `3`, DB health `2`.
- Focused regression ngày 18/10/2026 (`reporting_postgres_integration_test`, `reporting_kafka_integration_test`, `TransferJobHistoryTests`, `KafkaSinkContractTests`): **20/20 PASS**, `0 failed`, `0 skipped`.
- Nhóm source Kafka thuần không cần Elasticsearch (`Role`, `Comment`, `PostView`, `Media`, Jobs mapping): **19/19 PASS**, `0 failed`, `0 skipped`.
- `GatewayRouteTests`: **192/192 PASS**, `0 failed`, `0 skipped`.
- Full `tests/Tests/Tests.csproj` ngày 18/10/2026 với local services được bypass proxy đúng qua `NO_PROXY`: **928/928 PASS**, `0 failed`, `0 skipped`.
- Live integration đã chạy với PostgreSQL `5432`, Kafka `9092`, Schema Registry `8081`: migration/schema/index/health/cancellation, Avro consume/commit/restart và DB-failure no-commit đều có bằng chứng thực thi. Production `docker compose config --quiet` cũng **PASS** với env synthetic chỉ phục vụ interpolation.
- Lỗi `127.0.0.1:9` ở các lượt trước là do `HTTP_PROXY/HTTPS_PROXY/ALL_PROXY` của môi trường Codex; không còn được tính là fail ứng dụng sau khi thêm local service hosts vào `NO_PROXY`.
- Warning còn lại khi build `Tests` là advisory có sẵn của `System.Security.Cryptography.Pkcs 10.0.0` (`NU1902/NU1903`) và nullability warning có sẵn tại `ElasticsearchTests.cs`; Reporting build riêng không có warning.

Hai defect backend thực tế phát hiện trong lượt retest 18/10/2026:

- Jobs history lọc sau `Take(limit)` làm response thiếu item dù còn row hợp lệ phía sau; đã đổi sang keyset scan theo `(CreatedAt, Id)` và lấp đủ requested limit.
- Shared `KafkaSink` commit chính offset vừa xử lý (`0`) thay vì next offset (`1`), nên restart có thể replay message cuối; đã commit max offset `+1` theo từng partition và graceful `consumer.Close()` khi dừng. Live Kafka regression **2/2 PASS** sau fix.

### 11.10 Typed Avro mirror refactor — 18/10/2026

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `RPT-AVRO-01` | P0 | Chỉ giữ 12 `.avsc` canonical trong `src/Contracts/Avro/Schemas` và generate bằng `scripts/gen-contracts-avro.ps1` | **PASS** — 12 schema, 33 class generated trong Contracts. |
| `RPT-AVRO-02` | P0 | 12 generated records trong Contracts có wire schema/full name đúng canonical schema | **PASS** — 12/12 automated contract tests. |
| `RPT-AVRO-03` | P0 | Consumer kế thừa shared `KafkaSink<EntityKey, TAvro>`, typed message và convert trực tiếp sang report entity | **PASS (CODE AUDIT)** — 12 consumer đã chuyển. |
| `RPT-AVRO-04` | P0 | Typed mirror insert/update/delete/replay cùng key, tombstone và EF tracker | **PASS** — mirror suite 10/10 dùng generated typed `Role`. |
| `RPT-AVRO-05` | P0 | Xóa 12 `*ProjectionMapper.cs` và bỏ `GenericRecord` khỏi Reporting consumer flow | **PASS** — mapper cũ đã xóa; typed projection suite chạy trực tiếp qua 12 consumer. |
| `RPT-AVRO-06` | P0 | Typed consumer đọc schema hiện tại và historical compatible writer schema | **PASS** — generated `Role` chạy live qua Kafka + Schema Registry; historical compatible writer schema tiếp tục **5/5 PASS** bằng binary decode. |
| `RPT-AVRO-07` | P1 | Generator duy nhất cho Contracts và CI chạy Reporting test project riêng | **PASS LOCAL / CI CHƯA CHẠY** — `gen-contracts-avro.ps1` giữ namespace nguồn; pipeline đã thêm `Reporting.Tests`. |
| `RPT-AVRO-08` | P0 | Không còn `Sinks/Avro` trong Auth/Post/Media/Notification/Jobs và không còn `Reporting.Infrastructure/Avro` | **PASS** — automated contract test kiểm tra 6 path cũ không tồn tại. |

- `dotnet build src/Services/Reporting/Reporting.Grpc/Reporting.Grpc.csproj --no-restore -m:1 -p:BuildInParallel=false -p:UseSharedCompilation=false`: **PASS**, 0 warning / 0 error.
- `dotnet test tests/Reporting.Tests/Reporting.Tests.csproj --no-restore -m:1 -p:BuildInParallel=false -p:UseSharedCompilation=false`: **88/88 PASS**.
- Reporting tests được tách thành `tests/Reporting.Tests`; generated Avro hiện compile duy nhất trong `Contracts` và được cả source service lẫn Reporting dùng chung.

### 11.11 Consolidate dashboard API vào Reporting — 18/10/2026

| ID | Mức | Case | Kết quả |
| --- | ---: | --- | --- |
| `RPT-API-01` | P0 | Auth/Post/Media/Notification/Jobs không còn khai báo RPC `GetAdmin*Dashboard` | **PASS (CODE AUDIT)** — 5 RPC cũ đã xóa khỏi proto nguồn. |
| `RPT-API-02` | P0 | Xóa application service/method/DI và test thống kê cũ ở 5 source service | **PASS (CODE AUDIT)** — không còn symbol dashboard cũ trong source service. |
| `RPT-API-03` | P0 | Chỉ Reporting còn 5 RPC dashboard và implementation tương ứng | **PASS (CODE AUDIT)** — symbol chỉ còn trong `reporting.proto` và `ReportingGrpcServiceImpl`. |
| `RPT-API-04` | P0 | 5 route `/api/admin/dashboard/*` của Gateway đều dispatch sang `reporting` | **PASS** — `GatewayRouteTests` **192/192**; config audit đủ 5 route. |
| `RPT-API-05` | P1 | Client tiếp tục dùng 5 HTTP dashboard endpoint qua Gateway | **PASS (CODE AUDIT)** — `dashboardService.ts` dùng đúng `/api/admin/dashboard/*`. |
| `RPT-API-06` | P0 | Solution build sau khi xóa API cũ và gom Avro vào Contracts | **PASS** — `dotnet build App.slnx --no-restore ...`: 0 error; chỉ còn warning package/nullability có sẵn. |

- Verification độc lập được tách cho 2 agent read-only: `GatewayRouteTests` **192/192 PASS** và source Kafka/Avro (`Role`, `Comment`, `PostView`, `Media`, Jobs mapping) **19/19 PASS**; hai agent không chỉnh sửa file.
