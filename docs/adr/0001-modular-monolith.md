# ADR 0001 — Modular Monolith thay vì Microservices

- **Trạng thái:** Chấp nhận
- **Ngày:** 2026-11

## Bối cảnh
TutorMatch có 12 nghiệp vụ tách bạch (Identity, Profiles, Catalog, Matching, Classroom, Billing, Reviews, Chat,
Notification, Moderation, Support, Analytics). Nhóm phát triển nhỏ, triển khai trên 1 máy chủ, môn học yêu cầu thể hiện
rõ kiến trúc và design pattern. Microservices đem lại khả năng scale độc lập nhưng kèm chi phí vận hành lớn
(service discovery, message broker, distributed transaction, nhiều database, CI/CD phức tạp).

## Quyết định
Một tiến trình ASP.NET Core duy nhất (Client–Server), chia thành 12 module theo Bounded Context:
- Mỗi module 2 project: `TutorMatch.Modules.X` (mọi class `internal`, chỉ `XModule : IModule` public) và
  `TutorMatch.Modules.X.Contracts` (interface `IXModuleApi`, DTO, integration event).
- Module khác chỉ được tham chiếu `*.Contracts` — kiểm chứng bằng **ArchitectureTests** (NetArchTest).
- Giao tiếp đồng bộ qua contract (SOA trong tiến trình), bất đồng bộ qua `IEventBus` (integration event).
- Mỗi module một schema SQL + DbContext riêng (ADR 0002).

## Hệ quả
- (+) Ranh giới rõ như microservices, nhưng deploy/debug như ứng dụng đơn; giao dịch trong 1 module là ACID.
- (+) Tách thành service sau này chỉ cần thay `InMemoryEventBus` bằng broker (RabbitMQ) và contract bằng HTTP/gRPC client.
- (−) Scale theo cả khối; event bus trong bộ nhớ không bền khi tiến trình dừng giữa chừng (chấp nhận ở phạm vi đồ án;
  hướng nâng cấp: Outbox).
