# ADR 0005 — Tái sử dụng 2 app React & AI là tuỳ chọn

- **Trạng thái:** Chấp nhận

## Bối cảnh
Đã có sẵn 2 giao diện React (admin, học viên/gia sư) dùng dữ liệu mẫu và gọi Gemini trực tiếp từ trình duyệt
(lộ API key). Môi trường phát triển là Visual Studio 2026.

## Quyết định
- Giữ React + Vite, đưa vào solution bằng `.esproj`; Vite proxy `/api`, `/hubs`, `/uploads` sang API (không cần CORS khi dev).
- Thay dữ liệu mẫu bằng tầng API (axios + React Query) và lớp adapter DTO → kiểu dữ liệu UI cũ, giữ giao diện.
- web-user một app 2 vai trò, **menu riêng theo vai trò** (gia sư: Tổng quan, Học phí & Hoa hồng, Đánh giá của tôi…).
- Gọi AI chỉ ở backend qua port `IAiTextGenerator` (Gemini). Không cấu hình key → thuật toán luật thay thế
  (sentiment, gợi ý vận hành). Key đặt bằng user-secrets, không bao giờ ở frontend.

## Hệ quả
- (+) Tiết kiệm thời gian giao diện; không lộ khoá bí mật; hệ thống chạy đủ chức năng khi không có Internet/AI.
- (−) Một số component cũ to, chứa mã mock không còn dùng — dọn dần.
