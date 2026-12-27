# App observability

Stack quan sát hệ thống được khởi động tự động cùng cả `docker-compose.yml` và
`docker-compose.infrastructure.yml` thông qua Compose `include`.

## Thành phần

- Grafana: dashboard, Explore, liên kết metrics - logs - traces.
- Prometheus: metrics ứng dụng, container và hạ tầng; lưu 15 ngày mặc định.
- Loki: log OpenTelemetry của ứng dụng và stdout của container hạ tầng; lưu 7 ngày.
- Tempo: distributed traces và service graph; lưu 7 ngày.
- OpenTelemetry Collector: nhận OTLP gRPC/HTTP từ toàn bộ dịch vụ .NET.
- Grafana Alloy: PostgreSQL, Redis, Kafka, Elasticsearch, cAdvisor, Docker logs và synthetic probes.
- Alertmanager: nhận alert từ Prometheus; receiver mặc định chưa gửi ra kênh ngoài.

## Khởi động

Toàn bộ hệ thống:

```bash
docker compose up -d --build
```

Chỉ hạ tầng để chạy các service .NET trên máy host:

```bash
./_run_infra.sh
```

Ứng dụng chạy ngoài Docker mặc định gửi OTLP tới `http://localhost:4317`.
Dashboard dùng telemetry presence làm liveness cho chế độ này; synthetic HTTP/gRPC
probe được dùng khi toàn bộ service chạy trong Compose.

## Truy cập

| Thành phần   | Địa chỉ                  |
| ------------ | ------------------------ |
| Grafana      | `http://localhost:3001`  |
| Prometheus   | `http://localhost:9090`  |
| Alertmanager | `http://localhost:9093`  |
| Loki         | `http://localhost:3100`  |
| Tempo        | `http://localhost:3200`  |
| Alloy UI     | `http://localhost:12345` |

Grafana mặc định dùng `admin` / `admin` cho môi trường local. Nên đặt
`GRAFANA_ADMIN_USER` và `GRAFANA_ADMIN_PASSWORD` trước khi dùng ngoài máy phát triển.

## Biến cấu hình

- `OBSERVABILITY_ENVIRONMENT`: nhãn môi trường, mặc định `development`.
- `OBSERVABILITY_TRACING_SAMPLING_RATIO`: tỷ lệ lấy mẫu trace từ `0` đến `1`, mặc định `1`.
- `PROMETHEUS_RETENTION`: thời gian giữ metrics, mặc định `15d`.
- `GRAFANA_ADMIN_USER`, `GRAFANA_ADMIN_PASSWORD`: tài khoản quản trị Grafana.
- `OTEL_SDK_DISABLED=true`: tắt OpenTelemetry cho một tiến trình .NET.

## Dashboard và cảnh báo

- `App System Overview`: health, request rate, error rate, p95, CPU, memory, logs và traces.
- `App Infrastructure`: PostgreSQL, Redis, Kafka, Elasticsearch, container metrics và logs.
- Prometheus đã có rule cho service down, error rate, latency, exporter down và resource pressure.

Trạng thái service trên dashboard và rule `AppServiceUnavailable` dùng heartbeat
`dotnet_process_cpu_count` từ OpenTelemetry. Vì vậy backend có thể chạy trực tiếp trên
máy host; không cần chạy các project .NET trong Docker. Synthetic probes vẫn được giữ
để chẩn đoán endpoint khi toàn bộ application chạy trong Compose.

Metric heartbeat được export mỗi 10 giây mặc định; dashboard chuyển `DOWN` khi sample
cũ hơn 90 giây. Có thể thay đổi bằng `Observability__MetricExportIntervalMilliseconds`
hoặc `OTEL_METRIC_EXPORT_INTERVAL`.

Muốn gửi cảnh báo ra Slack, Telegram hoặc email, bổ sung receiver tương ứng trong
`observability/alertmanager/alertmanager.yml`.

## Windows / Docker Desktop

Alloy cần Docker socket và các mount hệ thống cho cAdvisor. Hãy dùng Docker Desktop
với backend WSL2. Nếu policy máy không cho privileged container, metrics container có
thể không xuất hiện nhưng metrics ứng dụng, database, logs và traces vẫn hoạt động.

Tempo 3.0 có thể ghi `no jobs found` ở mức error khi backend worker không có công việc
compaction trong hệ thống ít traffic. Readiness và trace ingest vẫn bình thường; cấu hình
đã tăng backoff lên 5-15 phút để hạn chế log nhiễu cho tới khi upstream sửa hành vi này.
