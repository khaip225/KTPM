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

## Chạy lần đầu

```powershell
# 1. Cài package frontend
cd frontend/web-admin; npm install; cd ../web-user; npm install; cd ../..

# 2. Tin cậy chứng chỉ HTTPS dev (một lần)
dotnet dev-certs https --trust
```

Không cần tạo database bằng tay: ở môi trường Development, API **tự chạy EF migrations** cho từng module
(schema `identity`, `profile`, `catalog`...) và **seed** danh mục/môn học + 3 tài khoản demo khi khởi động.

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
| Gia sư | tutor@tutormatch.vn | Tutor@123 | http://localhost:3001 |
| Học viên | student@tutormatch.vn | Student@123 | http://localhost:3001 |

**OTP khi đăng ký:** ở Development, mã OTP hiển thị ngay trên màn hình xác thực (khung vàng) và in trong log API
(`[OTP] Mã ...`). Muốn gửi email thật: đặt `Otp:Channel = "Email"` và cấu hình `Smtp:*` bằng user-secrets.

## Cấu hình bí mật

`appsettings.Development.json` có sẵn một JWT signing key **chỉ để dev**. Môi trường khác phải đặt key riêng:

```powershell
cd backend/src/Bootstrapper/TutorMatch.Api
dotnet user-secrets set "Jwt:SigningKey" "<chuỗi ngẫu nhiên tối thiểu 32 ký tự>"
dotnet user-secrets set "Storage:Provider" "Cloudinary"          # tuỳ chọn
dotnet user-secrets set "Storage:Cloudinary:CloudName" "..."     # tuỳ chọn
```

## API Phase 1

| Module | Endpoint chính |
|---|---|
| Identity | `POST /api/v1/auth/register · verify-otp · resend-otp · login · refresh · logout · change-password` |
| Identity (Admin) | `POST /api/v1/admin/accounts` · `PUT /admin/accounts/{id}/status` · `DELETE /admin/accounts/{id}` |
| Profiles | `GET /api/v1/me` · `PUT /me/profile · /me/tutor-profile · /me/student-profile` · `POST /me/avatar · /me/kyc-documents` |
| Profiles (Admin) | `GET /api/v1/admin/users[/{id}]` · `PUT /admin/users/{id}/note` · `GET /admin/kyc` · `POST /admin/kyc/{id}/approve · reject` |
| Catalog | `GET /api/v1/catalog/categories · subjects · grade-levels` · Admin CRUD `/api/v1/admin/catalog/...` |

Endpoint nền tảng: `GET /health` (sống), `GET /health/ready` (kết nối SQL Server), `GET /api/v1/system/info`.

## Kiểm thử

```powershell
dotnet test TutorMatch.slnx
```
- **UnitTests**: Result, Specification, Mediator pipeline, interceptor audit/soft delete/domain events.
- **ArchitectureTests**: Dependency Rule (Domain không phụ thuộc EF/ASP.NET), module không tham chiếu
  nội bộ module khác, module chỉ public lớp `XxxModule`, mỗi module có schema riêng.
- **IntegrationTests**: khởi động toàn bộ API trong bộ nhớ trên database riêng `TutorMatchDb_IntegrationTests`
  (tự xoá/tạo lại), kiểm thử luồng đăng ký → OTP → hồ sơ, khoá tài khoản, refresh token, phân quyền, KYC.

## Thêm một tính năng vào module (quy ước)

```
Modules/Catalog/TutorMatch.Modules.Catalog/
├── Domain/         Subject.cs (AggregateRoot), SubjectStatus.cs, Events/, Specifications/
├── Application/    Subjects/CreateSubject/{CreateSubjectCommand, Handler, Validator}.cs
├── Infrastructure/ CatalogDbContext.cs, Configurations/, Repositories/, Migrations/
└── Api/            SubjectsController.cs  (kế thừa ApiControllerBase, chỉ gọi Sender.Send)
```
