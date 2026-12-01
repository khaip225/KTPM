# ADR 0004 — CQRS + Mediator tự viết với pipeline behaviors

- **Trạng thái:** Chấp nhận

## Bối cảnh
Controller không nên chứa nghiệp vụ; các mối quan tâm cắt ngang (log, validate, ghi nhật ký hệ thống) không nên lặp ở
từng handler. MediatR từ v13 đổi giấy phép thương mại.

## Quyết định
- Tự viết Mediator nhỏ: `ISender`, `ICommand`/`ICommand<T>`/`IQuery<T>`, `IRequestHandler`.
- Pipeline (Chain of Responsibility): `LoggingBehavior → ValidationBehavior (FluentValidation) → AuditBehavior`.
  `AuditBehavior` ghi mọi Command thành công vào `analytics.system_logs` qua port `IAuditTrail` (Adapter ở module Analytics).
- Handler trả `Result`/`Result<T>`; `ApiControllerBase` map lỗi sang ProblemDetails (400/403/404/409).
- Query dùng read service / projection `AsNoTracking`.

## Hệ quả
- (+) Controller mỏng, handler dễ unit test; thêm cross-cutting concern chỉ cần thêm 1 behavior.
- (−) Thêm một lớp gián tiếp khi đọc code (Controller → Command → Handler).
