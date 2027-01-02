# Reporting Dashboard Plan

## Mục tiêu

Reporting Service đọc dữ liệu đã enrich từ Kafka và mirror các field cần cho dashboard vào Reporting DB. Service không đọc trực tiếp database nghiệp vụ và không tự xây thêm cơ chế projection/checkpoint bên cạnh Kafka.

```text
Service DB
   ↓ CDC
Service enrich worker
   ↓
Enriched Kafka topic
   ↓
Reporting KafkaSink
   ↓ typed Avro record → report entity
Repository<TEntity> + UnitOfWork
   ↓
Reporting DB
   ↓
Reporting gRPC
   ↓
Gateway /api/admin/dashboard/*
```

## Nguyên tắc triển khai

- Mỗi bảng report là mirror rút gọn của một enriched topic.
- Mỗi consumer kế thừa `KafkaSink<EntityKey, TAvro>` với class `ISpecificRecord` được generate từ schema Avro dùng chung trong `src/Contracts/Avro/Schemas`, giống `RoleElsSink`.
- Cả Auth/Post/Media/Notification/Jobs và Reporting dùng chung 14 schema + generated classes trong `src/Contracts/Avro`. Chạy `./scripts/gen-contracts-avro.ps1` sau khi sửa schema. Generated class giữ nguyên namespace CLR/full name hiện tại như `Auth.Infrastructure.Sinks.Avro` để producer/consumer không cần đổi `using` và Apache.Avro `SpecificDatumReader` vẫn resolve đúng wire full name.
- Consumer chỉ chọn topic, chuyển field từ typed Avro sang report entity ngay tại consumer rồi gọi `ReportingMirrorService<TEntity>`; không cần các lớp `*ProjectionMapper` hoặc `GenericRecord`.
- Value message được upsert theo `Id`; tombstone được delete theo `EntityKey.Id`.
- Repository preload các ID khác nhau của batch bằng một query. Message sau đó được áp dụng tuần tự theo thứ tự Kafka trả về; batch chỉ gọi `SaveChangesAsync` một lần và clear EF change tracker sau khi commit.
- Repository Reporting kế thừa `Repository<TEntity>` và `ReportingUnitOfWork` kế thừa `UnitOfWork<ReportingDbContext>` từ `Contracts`. Sáu dashboard query chỉ dùng `IReportingUnitOfWork`; không inject `DbContext` trực tiếp và không có generic `TReportingDbContext`/`ReportingContentDashboardQuerySource` riêng.
- Kafka chịu trách nhiệm consumer offset và retry. Reporting DB không lưu `source_partition`, `source_offset`, checkpoint hoặc runtime rebuild state.
- Mỗi Reporting consumer dùng trực tiếp tên sink làm consumer group; không có `ReportingOptions`, suffix riêng hoặc option bổ sung trong shared Kafka library.

## Schema Reporting DB

Reporting DB có đúng 14 bảng mirror:

```text
report_users
report_roles
report_posts
report_comments
report_post_views
report_categories
report_tags
report_series
report_short_links
report_short_link_clicks
report_media_files
report_newsletter_subscriptions
report_telegram_subscriptions
report_broadcast_jobs
```

Mỗi entity có `Id` là primary key, không auto-generate. Các bảng chỉ giữ field cần cho dashboard và index phục vụ query tương ứng.

## Enriched source

Các source thay đổi để payload đủ cho Reporting:

- Auth user: `IsEmailConfirmed`, `LastLoginAt` và role data.
- Auth role: `GrantAllPermissions`.
- Post: post taxonomy đầy đủ; topic mới `post.Comments` và `post.Views`.
- Media: CDC `media_files` và topic mới `media.Files`.
- Notification: newsletter và Telegram subscriptions hiện có.
- Jobs: broadcast thêm `Succeeded` và `Failed` từ `ResultJson`.

Schema Avro mới phải giữ default cho các field mới để đọc được record cũ khi các field đó chưa tồn tại. Schema chỉ được sửa tại `src/Contracts/Avro/Schemas`; sau đó chạy lại `scripts/gen-contracts-avro.ps1` và kiểm tra schema contract của cả 14 topic.

## Reporting consumers

| Nhóm | Topic | Bảng |
| --- | --- | --- |
| Auth | `auth.Users`, `auth.Roles` | `report_users`, `report_roles` |
| Post | `post.Posts`, `post.Comments`, `post.Views` | `report_posts`, `report_comments`, `report_post_views` |
| Taxonomy | `post.Categories`, `post.Tags`, `post.Series` | `report_categories`, `report_tags`, `report_series` |
| Link rút gọn | `post.ShortLinks`, `post.ShortLinkClicks` | `report_short_links`, `report_short_link_clicks` |
| Media | `media.Files` | `report_media_files` |
| Notification | `notification.NewsletterSubscriptions`, `notification.TelegramSubscriptions` | hai bảng subscription |
| Jobs | `jobs.BroadcastJobs` | `report_broadcast_jobs` |

## Dashboard query

Reporting Application cung cấp sáu dashboard:

- Identity: user, role, top role và daily activity.
- Content: post, comment, taxonomy, view/save và daily activity.
- Link rút gọn gồm trạng thái hiện tại, link mới, lượt mở theo ngày, so sánh với kỳ trước, xếp hạng theo link, nguồn, thiết bị, loại đích và chiến dịch UTM.
- Media: file count/bytes, MIME group, missing alt và daily activity.
- Notification: newsletter, Telegram, active audience và daily activity.
- Broadcast: trạng thái, lịch chạy, recipient result, channel và recent jobs.

Mỗi query áp quyền hiện tại và đọc các repository qua `IReportingUnitOfWork`. Reporting gRPC giữ shape response tương thích với dashboard hiện tại; Gateway chuyển sáu route `/api/admin/dashboard/*` sang Reporting. Các RPC/dashboard implementation cũ trong Auth/Post/Media/Notification/Jobs được xóa để chỉ còn một đường thống kê qua Reporting.

## Bootstrap và rebuild

Bootstrap bình thường dùng migration tạo schema, sau đó consumer group hiện tại tiếp tục đọc Kafka.

Khi cần rebuild, vận hành viên dừng Reporting, làm rỗng hoặc recreate Reporting DB, reset/delete offset của các Reporting consumer group hiện tại về đầu topic rồi khởi động lại. Chi tiết ở [reporting-dashboard-rebuild.md](reporting-dashboard-rebuild.md).

Không có hosted rebuild service, auto truncate, source initialization suffix, bảng checkpoint hoặc bảng runtime state.

## Kiểm thử bắt buộc

- EF model có đúng 14 bảng, primary key `long` không generated và đủ dashboard index.
- Mirror service: insert, update, tombstone delete, tombstone thiếu là no-op, nhiều ID độc lập, nhiều event cùng key theo thứ tự batch, replay cùng value không tạo duplicate và clear change tracker sau batch.
- Tất cả typed Avro record trong Contracts giữ nguyên wire schema hiện tại; test xác nhận đủ 14 schema, 36 generated class, không còn bản sao `Sinks/Avro` trong 5 service hoặc `Reporting.Infrastructure/Avro`, đồng thời kiểm tra default và dữ liệu mirror đúng theo enriched payload.
- Từng dashboard kiểm tra metric, permission matrix, clamp/default, sorting, malformed JSON và zero-fill daily series.
- Gateway kiểm tra đủ sáu route và query mapping.
- Build Reporting, migration audit và DB readiness health check.
- Full-stack PostgreSQL/Kafka/Schema Registry cần retest trước rollout: boot DB rỗng, upsert/tombstone từng topic, consumer retry, rebuild generation mới và catch-up live.

## Phạm vi cố ý giữ đơn giản

Reporting không thêm reducer offset, conditional SQL theo source offset, custom Kafka checkpoint, custom lag meter hoặc rebuild coordinator. Nếu sau vận hành có bằng chứng cụ thể về duplicate/out-of-order vượt đảm bảo của consumer hiện tại, bổ sung cơ chế nhỏ nhất cho lỗi thực tế đó.
