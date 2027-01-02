# Chạy, kiểm thử và vận hành

## Chuẩn bị môi trường

- Dùng **.NET SDK 10**, **Bun** và **Docker Compose v2** khi cần hạ tầng. [`App.slnx`](../App.slnx), [`src/Client/package.json`](../src/Client/package.json), [`.gitlab-ci.yml`](../.gitlab-ci.yml) và [`.github/workflows/ci.yml`](../.github/workflows/ci.yml) là nơi đối chiếu SDK, script và test runtime hiện hành. Trên Windows PowerShell, dùng `bun.cmd` nếu execution policy chặn shim `bun.ps1`.
- Đối chiếu biến môi trường từ [`.env.example`](../.env.example), `appsettings*.json` của host và các override trong Compose. Dùng giá trị môi trường phát triển do dự án cấp. Với `dotnet run` trực tiếp, thiết lập biến trong process/terminal hoặc dùng launch profile có `envFile`. Compose đọc `.env` khi nội suy biến. JWT signing key của Auth và verification key ở các host phải cùng cặp. Kiểm tra cấu hình service key theo [Jobs README](../src/Services/Jobs/README.md) khi chạy import/export.
- Các script shell của repo giữ LF theo [`.gitattributes`](../.gitattributes). Chọn Git Bash/WSL hoặc `.cmd`/`.ps1` phù hợp với hệ điều hành và task.

## Chạy local

1. **Backend bằng container.** Từ gốc repo, chạy `docker compose up -d --build`. [`docker-compose.yml`](../docker-compose.yml) khởi động Gateway, các service nghiệp vụ, PostgreSQL, Redis, Kafka, registry, Debezium, Elasticsearch và include observability. Các job init đăng ký connector và tạo index. Compose mặc định này chưa có Client.
2. **Backend qua debugger.** Dùng `docker compose -f docker-compose.infrastructure.yml up -d` cho dependency, rồi build và chạy host cần thiết bằng [`.vscode/launch.json`](../.vscode/launch.json) hoặc `dotnet run --project <đường dẫn project>`. VS Code có cấu hình `All Services`. Chọn một chế độ mỗi lần để tránh trùng cổng. Script [`_run_infra.sh`](../_run_infra.sh) dành cho thiết lập WSL cục bộ với đường dẫn cố định.
3. **Client.** Từ gốc repo, cài dependency và chạy Next.js.

   ```powershell
   cd src/Client
   bun install --frozen-lockfile
   bun run dev
   ```

   Truy cập `http://localhost:3000`. [`next.config.ts`](../src/Client/next.config.ts) rewrite `/api/*` sang `GATEWAY_URL`, mặc định `http://localhost:5000`. Jobs upload import/WebSocket dùng origin realtime riêng, mặc định `http://localhost:5006`. Khi đổi origin Client, đối chiếu Gateway CORS và `Jobs:ImportAllowedOrigins`.
4. **Smoke test.** Kiểm tra `GET /status` của Gateway và `/health/live`, `/health/ready` tại host phù hợp. `Program.cs` của Gateway bật `/swagger` ngoài môi trường Production. Với task search hoặc dashboard, kiểm tra thêm trạng thái connector/worker và thử một bản ghi đã tới consumer. Với upload/media hoặc Telegram, kiểm tra cổng HTTP tương ứng và đường ingress đã dùng.

| Cổng local mặc định | Điểm vào |
| --- | --- |
| `3000` | Next.js Client |
| `5000` | HTTP Gateway |
| `5001`–`5005` | gRPC Auth, Post, Media, Notification, Jobs theo thứ tự |
| `5006` | Jobs HTTP/1, upload import và WebSocket |
| `5007` | Reporting gRPC |
| `5008`, `5009` | Assistant gRPC và MCP server (HTTP/1, đường dẫn `/mcp`) |
| `5103`, `5104` | HTTP file Media và HTTP webhook Notification |

Trợ lý AI chỉ hiện khi có key. Lấy key miễn phí tại [Google AI Studio](https://aistudio.google.com/apikey), rồi đặt `Ai__ApiKey` trong `.env` khi chạy qua debugger hoặc `AI_API_KEY` khi chạy bằng Compose. Muốn chạy không cần key, dùng Ollama với `Ai__Provider=openai-compatible`, `Ai__BaseUrl=http://localhost:11434/v1` và `Ai__Model` là model có hỗ trợ gọi tool.

Media lưu file trên Cloudinary khi có đủ `Storage__Cloudinary__CloudName`, `Storage__Cloudinary__ApiKey`, `Storage__Cloudinary__ApiSecret` trong `.env` (với Compose là các biến `CLOUDINARY_*`). Không điền thì file nằm trên đĩa ngoài source: thư mục `VietBlog/media` trong `LocalApplicationData` của user, hoặc volume `media-data` với Compose. Điền thiếu thì Media không khởi động.

Khi chạy container, kiểm tra `ports` trong Compose để biết cổng nào được bind ra host. URL dùng giữa container theo tên service. URL do browser dùng, như link `/uploads` và WebSocket, phải resolve từ trình duyệt.

## Kiểm thử

Từ gốc repo, dùng project test chung. Chọn filter bằng tên class hiện có.

```powershell
dotnet restore App.slnx
dotnet build App.slnx --no-restore
dotnet test tests/Tests/Tests.csproj --filter 'FullyQualifiedName~GatewayRouteTests|FullyQualifiedName~GrpcDispatcherConversionTests|FullyQualifiedName~CronJobScheduleTests'
```

Với integration test, xem [`tests/Tests`](../tests/Tests) theo service và fixture `host_*.cs` trước khi chạy rộng. Nhiều fixture dùng PostgreSQL qua `postgres.internal:5432`, Redis qua `redis.internal:6379`, Elasticsearch qua `els.internal:9200`. `.gitlab-ci.yml` và `.github/workflows/ci.yml` tạo các tên này trong môi trường CI. Local cần endpoint và DNS tương ứng của hạ tầng test. Các fixture PostgreSQL tạo/xóa DB test dạng `<service>_test_<guid>`. Dùng hạ tầng test riêng. Khi dependency đã sẵn sàng, chạy `dotnet test tests/Tests/Tests.csproj` để chạy cả suite.

Từ [`src/Client`](../src/Client), chạy lệnh phù hợp với phần đã sửa.

```powershell
bun test ../../tests/Client
bun x tsc --noEmit
bun run lint
bun run build
```

| Thay đổi | Kiểm tra qua điểm vào |
| --- | --- |
| Route/RPC | Dùng URL thật và kiểm tra bind path/query/body, response, lỗi và quyền. Chọn `tests/Tests/gateway` và test của service đích. |
| View/form/menu | Mở đúng route Next, kiểm tra trạng thái dữ liệu và thao tác dẫn đến request thực. Chọn test Client theo tên feature. Với thay đổi quyền admin, thử vào URL trực tiếp. |
| DB/CDC/search/Reporting | Xác nhận schema hoặc mapping hiệu lực, record đi đến sink/projection và API đọc được dữ liệu. Xem [luồng dữ liệu](data-flows.md). |
| Tool của trợ lý AI | Chạy `tests/Tests/assistant`. Test có `FactDebugOnly` gọi AI thật nên chỉ chạy khi có debugger: bấm **Debug Test** trong IDE. `dotnet test` và CI luôn bỏ qua chúng. Key lấy từ biến môi trường, `.env` (`Ai__ApiKey`) rồi đến `appsettings.json` của Assistant. |
| Job | Kiểm tra tạo job, trạng thái tiến độ hoặc reload, file/kết quả và nhánh lỗi. Với retry, chạy lại trên cùng input và đối chiếu kết quả. Chọn `tests/Tests/jobs` và test nguồn/đích nếu có. |

## Triển khai và quan sát

- Pipeline có hai bản tương đương: GitLab ở [`.gitlab-ci.yml`](../.gitlab-ci.yml), GitHub ở [`ci.yml`](../.github/workflows/ci.yml) và [`release.yml`](../.github/workflows/release.yml). Khi đổi bước kiểm thử, image matrix, phiên bản Bun hoặc service test, sửa cả hai. Phần kiểm tra cấu hình và deploy dùng chung [`release-preflight.sh`](../scripts/release-preflight.sh) và [`ci-deploy.sh`](../scripts/ci-deploy.sh). [DEPLOYMENT.md](../DEPLOYMENT.md) mô tả biến CI/CD và VPS. [`docker-compose.production.yml`](../docker-compose.production.yml) là overlay image production và Client. [`scripts/deploy-production.sh`](../scripts/deploy-production.sh) thực thi rollout Compose. Đối chiếu image matrix và biến build Client trong CI khi đổi cấu hình phát hành.
- [Observability README](../observability/README.md) chỉ các dashboard, alert, endpoint và stack Prometheus, Grafana, Loki, Tempo, Alloy, OpenTelemetry Collector. Khi điều tra một request chạy xuyên service, bắt đầu ở Gateway rồi lần trace/log của service đích. Với CDC/worker, đối chiếu lag, DB/index và tiến độ job. Dùng [Reporting rebuild](reporting-dashboard-rebuild.md) cho tác vụ replay riêng của Reporting.
- [Báo cáo kiểm thử UI](../UI_TEST_REPORT_2026-10-12.md) ghi lại kết quả của đợt kiểm thử trước đó. Dùng code và test hiện tại để xác minh hành vi của phiên bản đang sửa.
