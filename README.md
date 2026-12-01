# TutorMatch — Hệ thống Quản lý Gia sư & Học viên Thông minh

Đồ án môn **Kiến trúc phần mềm**. Kiến trúc: **Client–Server** + **Modular Monolith** (ASP.NET Core 10 Web API)
với 12 module theo **Clean Architecture**, 2 SPA **React** (Admin, Học viên/Gia sư), **SQL Server**.

Chi tiết quyết định kiến trúc, design pattern, database, lộ trình: xem [`plan.md`](plan.md).

## Cấu trúc

```
TutorMatch.slnx                     ← mở file này bằng Visual Studio 2026
├── backend/
│   ├── src/
│   │   ├── Bootstrapper/TutorMatch.Api        Host + Composition Root (Program.cs, ModuleCatalog)
│   │   ├── BuildingBlocks/
│   │   │   ├── TutorMatch.SharedKernel         Entity, AggregateRoot, Result, Specification, IRepository
│   │   │   ├── TutorMatch.Application.Abstractions  Mediator (CQRS), pipeline behaviors, domain events
│   │   │   └── TutorMatch.Infrastructure.Shared     ModuleDbContext, interceptors, EfRepository, IModule
│   │   └── Modules/<Tên>/
│   │       ├── TutorMatch.Modules.<Tên>            Domain/ Application/ Infrastructure/ Api/  (internal)
│   │       └── TutorMatch.Modules.<Tên>.Contracts  Interface + DTO + event công khai cho module khác
│   └── tests/  UnitTests · IntegrationTests · ArchitectureTests (kiểm tra ranh giới module)
└── frontend/
    ├── web-admin/  (web-admin.esproj)  React — Admin dashboard     http://localhost:3000
    └── web-user/   (web-user.esproj)   React — Học viên & Gia sư   http://localhost:3001
```

## Yêu cầu

- Visual Studio 2026 với workload **ASP.NET and web development**
- .NET SDK 10 (đã ghim trong `global.json`)
- Node.js LTS (≥ 22)
- SQL Server **LocalDB** (`(localdb)\MSSQLLocalDB`, đi kèm Visual Studio)

> LocalDB chỉ có trên **Windows**. Trên macOS/Linux: chạy SQL Server bằng Docker rồi đổi connection string, ví dụ
> `dotnet user-secrets set "ConnectionStrings:Database" "Server=localhost,1433;Database=TutorMatchDb;User Id=sa;Password=<mật khẩu>;TrustServerCertificate=True"`
> (chạy trong thư mục `backend/src/Bootstrapper/TutorMatch.Api`).

## Chạy lần đầu

```powershell
# 0. Lấy mã nguồn
git clone https://github.com/khaip225/KTPM.git
cd KTPM

# 1. Cài package frontend
cd frontend/web-admin; npm install; cd ../web-user; npm install; cd ../..

# 2. Tin cậy chứng chỉ HTTPS dev (một lần)
dotnet dev-certs https --trust
```

Không cần tạo database bằng tay: ở môi trường Development, API **tự chạy EF migrations** cho từng module
(schema `identity`, `profile`, `catalog`...) và **seed** danh mục/môn học + các tài khoản demo khi khởi động.

Repo **không chứa** API key / mật khẩu (Gemini, SMTP, Cloudinary — chúng nằm trong user-secrets của từng máy).
Không cần chúng vẫn chạy đủ chức năng: OTP hiện ngay trên màn hình xác thực, AI dùng thuật toán luật, email chỉ ghi log.
Muốn bật thì tự đặt key của mình (xem [Cấu hình bí mật](#cấu-hình-bí-mật)). Kịch bản kiểm thử toàn bộ web: [`guide_test_dev.md`](guide_test_dev.md).

### Trong Visual Studio
1. Mở `TutorMatch.slnx`.
2. Thanh công cụ → chọn profile khởi chạy **"Full stack (API + Admin + User)"**
   (nếu không thấy: chuột phải Solution → *Configure Startup Projects* → *Multiple startup projects* →
   đặt `TutorMatch.Api`, `web-admin`, `web-user` = **Start**).
3. **F5** → Scalar UI `https://localhost:7001/scalar`, web-admin `http://localhost:3000`, web-user `http://localhost:3001`.

### Dòng lệnh
```powershell
dotnet run --project backend/src/Bootstrapper/TutorMatch.Api --launch-profile https
cd frontend/web-admin; npm run dev      # cửa sổ khác
cd frontend/web-user;  npm run dev      # cửa sổ khác
```

## Tài khoản demo (chỉ môi trường Development)

| Vai trò | Email | Mật khẩu | Đăng nhập tại |
|---|---|---|---|
| Admin | admin@tutormatch.vn | Admin@123 | http://localhost:3000 |
| Học viên | student@tutormatch.vn | Student@123 | http://localhost:3001 |
| Gia sư chưa KYC | tutor@tutormatch.vn | Tutor@123 | http://localhost:3001 — dùng để thử luồng nộp KYC |
| Gia sư đã KYC (5 người) | tutor2 … tutor6@tutormatch.vn | Tutor@123 | Có môn dạy, học phí, toạ độ ở các quận Đà Nẵng — dùng cho tìm kiếm/xếp hạng |
| Gia sư có hồ sơ, chưa KYC | tutor7@tutormatch.vn | Tutor@123 | http://localhost:3001 |

**OTP khi đăng ký:** ở Development, mã OTP hiển thị ngay trên màn hình xác thực (khung vàng) và in trong log API
(`[OTP] Mã ...`). Muốn gửi email thật: đặt `Otp:Channel = "Email"` và cấu hình `Smtp:*` bằng user-secrets.

## Cấu hình bí mật

`appsettings.Development.json` có sẵn một JWT signing key **chỉ để dev**. Môi trường khác phải đặt key riêng:

```powershell
cd backend/src/Bootstrapper/TutorMatch.Api
dotnet user-secrets set "Jwt:SigningKey" "<chuỗi ngẫu nhiên tối thiểu 32 ký tự>"
dotnet user-secrets set "Storage:Provider" "Cloudinary"          # tuỳ chọn
dotnet user-secrets set "Storage:Cloudinary:CloudName" "..."     # tuỳ chọn
dotnet user-secrets set "Ai:Gemini:ApiKey" "..."                 # tuỳ chọn — bật sentiment/insight bằng Gemini
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"              # tuỳ chọn — gửi email thông báo thật
```

Không cấu hình Gemini/SMTP hệ thống vẫn chạy đủ chức năng: phân tích sắc thái & gợi ý dùng thuật toán luật,
email thông báo chỉ ghi log `[Email giả lập]`. **Không bao giờ** đặt API key trong file `.env` của frontend.

## API

| Module | Endpoint chính |
|---|---|
| Identity | `POST /api/v1/auth/register · verify-otp · resend-otp · login · refresh · logout · change-password` |
| Identity (Admin) | `POST /api/v1/admin/accounts` · `PUT /admin/accounts/{id}/status` · `DELETE /admin/accounts/{id}` |
| Profiles | `GET /api/v1/me` · `PUT /me/profile · /me/tutor-profile · /me/student-profile` · `POST /me/avatar · /me/kyc-documents` |
| Profiles (Admin) | `GET /api/v1/admin/users[/{id}]` · `PUT /admin/users/{id}/note` · `GET /admin/kyc` · `POST /admin/kyc/{id}/approve · reject` |
| Catalog | `GET /api/v1/catalog/categories · subjects · grade-levels` · Admin CRUD `/api/v1/admin/catalog/...` |
| Matching (Phase 2) | `GET /api/v1/tutors` (lọc + xếp hạng) · `/tutors/{id}` · `POST /posts` · `GET /posts/mine` · `GET /posts` (gia sư) · `POST /posts/{id}/applications` · `.../accept · reject` · `GET /posts/{id}/recommended-tutors` · `POST /class-requests` · `.../accept · reject · cancel` |
| Classroom (Phase 2) | `GET /api/v1/classes/mine` · `/classes/{id}` · `POST .../confirm · decline-trial · cancel · complete` · `POST /classes/{id}/sessions` (slots hoặc weekly) · `PUT/POST .../sessions/{sid}[/cancel·makeup·complete]` · `GET /me/schedule` |
| Admin (Phase 2) | `GET /api/v1/admin/posts` · `POST /admin/posts/{id}/approve · reject` · `GET /admin/classes` |
| Notification (Phase 3) | `GET /api/v1/me/notifications` · `POST /me/notifications/{id}/read · read-all` · `POST /classes/{id}/notices` (gia sư) · Admin `GET/POST /admin/notifications/campaigns` · SignalR **`/hubs/notifications`** (sự kiện `notification`) |
| Chat (Phase 3) | `GET/POST /api/v1/chat/rooms` · `GET/POST /chat/rooms/{id}/messages` · `POST /chat/rooms/{id}/attachments` · `POST /chat/rooms/{id}/read` · SignalR **`/hubs/chat`** (`message`, `read`, `presence`, `typing`) |
| Billing (Phase 3) | `GET /api/v1/billing/me` · `PUT /billing/classes/{id}/billing-day` · `POST /billing/classes/{id}/payments` · `POST /billing/payments/{id}/confirm` · Admin `GET /admin/billing/commissions · revenue` · `POST /admin/billing/commissions/{id}/mark-paid` |
| Reviews (Phase 3) | `GET /api/v1/tutors/{id}/reviews` · `GET /reviews/about-me` (gia sư) · `GET /reviews/mine · eligible` · `POST /reviews` · `POST /reviews/{id}/reply · report` · Admin `GET /admin/reviews[/reports]` · `POST /admin/reviews/{id}/hide · show` · `POST /admin/reviews/reports/{id}/dismiss` |
| Moderation (Phase 4) | Admin `GET /api/v1/admin/moderation?status=&type=` · `POST /admin/moderation/{id}/approve · reject` |
| Support (Phase 4) | `GET/POST /api/v1/support/tickets` (multipart) · `GET /support/tickets/{id}` · `POST /support/tickets/{id}/messages · close` · Admin `GET /admin/support/tickets` · `PATCH /admin/support/tickets/{id}` |
| Analytics (Phase 4) | Admin `GET /api/v1/admin/analytics/dashboard · ai-insight · logs · users/{id}/activity` · Gia sư `GET /tutor/dashboard` |

Job định kỳ (Hangfire, dashboard `https://localhost:7001/jobs` — chỉ truy cập từ máy local): `matching.expire-posts` (mỗi giờ),
`classroom.session-reminders` (mỗi 5 phút), `billing.generate-tuition` (01:00 hằng ngày), `billing.reminders` (mỗi giờ).
Tắt bằng `BackgroundJobs:Enabled = false`. Có thể bấm "Trigger now" trên dashboard để chạy ngay khi kiểm thử.

Endpoint nền tảng: `GET /health` (sống), `GET /health/ready` (kết nối SQL Server), `GET /api/v1/system/info`.

## Kiểm thử

```powershell
dotnet test TutorMatch.slnx
```
- **UnitTests**: Result, Specification, Mediator pipeline, interceptor audit/soft delete/domain events.
- **ArchitectureTests**: Dependency Rule (Domain không phụ thuộc EF/ASP.NET), module không tham chiếu
  nội bộ module khác, module chỉ public lớp `XxxModule`, mỗi module có schema riêng.
- **IntegrationTests**: khởi động toàn bộ API trong bộ nhớ trên database riêng `TutorMatchDb_IntegrationTests`
  (tự xoá/tạo lại), kiểm thử luồng đăng ký → OTP → hồ sơ, khoá tài khoản, refresh token, phân quyền, KYC,
  ghép cặp → lớp học, lớp ACTIVE → hoa hồng → học phí → đánh giá → điểm hồ sơ, kiểm duyệt, chat BR-01, hỗ trợ, nhật ký.

Kịch bản kiểm thử thủ công **toàn bộ web** (3 vai trò, từng chức năng, kết quả mong đợi): xem [`guide_test_dev.md`](guide_test_dev.md).

## Thêm một tính năng vào module (quy ước)

```
Modules/Catalog/TutorMatch.Modules.Catalog/
├── Domain/         Subject.cs (AggregateRoot), SubjectStatus.cs, Events/, Specifications/
├── Application/    Subjects/CreateSubject/{CreateSubjectCommand, Handler, Validator}.cs
├── Infrastructure/ CatalogDbContext.cs, Configurations/, Repositories/, Migrations/
└── Api/            SubjectsController.cs  (kế thừa ApiControllerBase, chỉ gọi Sender.Send)
```
