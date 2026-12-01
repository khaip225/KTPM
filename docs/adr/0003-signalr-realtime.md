# ADR 0003 — SignalR cho chat & thông báo realtime

- **Trạng thái:** Chấp nhận

## Bối cảnh
FR-CHAT và NFR thông báo < 5 giây cần đẩy dữ liệu từ server xuống trình duyệt. SRS gốc nhắc Socket.IO (Node.js).

## Quyết định
Dùng **ASP.NET Core SignalR** (có sẵn trong framework, tự fallback WebSocket → SSE → long polling):
- `/hubs/notifications` (module Notification): sự kiện `notification`.
- `/hubs/chat` (module Chat): `message`, `read`, `presence`, `typing`.
- Xác thực JWT qua query `access_token`; `SubClaimUserIdProvider` dùng claim `sub` để gửi theo user (`Clients.User(id)`).
- Gửi tin vẫn qua REST (để dùng chung validate, BR-01, lưu DB, audit); hub chỉ để **đẩy** sự kiện.
- `PresenceTracker` đếm kết nối theo user trong bộ nhớ.

## Hệ quả
- (+) Không thêm runtime/ngôn ngữ; cùng cơ chế auth với REST.
- (−) Nhiều instance cần Redis backplane và presence dùng chung (ghi nhận là hướng mở rộng).
