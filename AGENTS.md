# Làm việc trong repo VietBlog

VietBlog gồm Client Next.js, Gateway HTTP và bảy service .NET/gRPC `Auth`, `Post`, `Media`, `Notification`, `Jobs`, `Reporting`, `Assistant`. [Bản đồ dự án](docs/project-map.md) chỉ service sở hữu từng nghiệp vụ, điểm vào trong code và test đi kèm.

## Từ yêu cầu đến thay đổi

1. **Định vị.** Tìm từ khóa của yêu cầu trong `src/Client/app`, `src/Client/services` và `src/Gateway/Gateway.Api/appsettings.json`. Từ cặp HTTP method + path, lần theo `serviceName` và `grpcMethod` đến `.proto`, lớp `*GrpcServiceImpl`, application service và test hiện có. Với worker hoặc dữ liệu đồng bộ, bắt đầu từ service sở hữu dữ liệu và đăng ký worker của nó. Hoàn tất khi xác định được điểm vào thực tế và hành vi hiện tại cần đổi.
2. **Xác định phạm vi.** Đối chiếu với tính năng gần nhất. Liệt kê các lớp bị tác động và điều kiện nghiệm thu quan sát được, gồm quyền, dữ liệu cũ hoặc retry nếu luồng có các nhánh đó.
3. **Sửa theo luồng.** Đọc tài liệu theo phạm vi bên dưới. Khi đổi hợp đồng, cập nhật nguồn hợp đồng, implementation và caller liên quan. Kiểm tra đăng ký DI, route và cấu hình tương ứng với môi trường cần chạy.
4. **Xác minh.** Chạy kiểm thử gần nhất và kiểm tra qua điểm vào thực tế của tính năng. Dùng [hướng dẫn phát triển](docs/development.md) để chọn lệnh và dependency. Khi bàn giao, ghi hành vi đã xác minh, lệnh đã chạy và phần còn thiếu nếu môi trường cản trở.

## Đọc theo phạm vi

- **API, UI, quyền hoặc tích hợp liên service.** Đọc [luồng triển khai tính năng](docs/feature-workflows.md) để lần theo Gateway, gRPC, Client, Jobs và các endpoint trực tiếp.
- **Schema DB, search, CDC, Kafka hoặc dashboard.** Đọc [luồng dữ liệu](docs/data-flows.md) để xác định migrations, bootstrap, producer, index và projection cần đổi.
- **Tool cho trợ lý AI.** Đọc [cách thêm tool](docs/feature-workflows.md#thêm-tool-cho-trợ-lý-ai) để chọn RPC, viết mô tả và khai báo quyền.
- **Local, kiểm thử hoặc triển khai.** Đọc [hướng dẫn phát triển](docs/development.md) để chọn chế độ chạy, đối chiếu CI và tìm tài liệu vận hành.
