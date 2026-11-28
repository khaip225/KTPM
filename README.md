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

# 2. Tạo database rỗng (Phase 1 trở đi bảng được tạo bằng EF migrations)
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -Q "IF DB_ID('TutorMatchDb') IS NULL CREATE DATABASE TutorMatchDb"

# 3. Tin cậy chứng chỉ HTTPS dev (một lần)
dotnet dev-certs https --trust
```

### Trong Visual Studio
1. Mở `TutorMatch.slnx`.
2. Thanh công cụ → chọn profile khởi chạy **"Full stack (API + Admin + User)"**
   (nếu không thấy: chuột phải Solution → *Configure Startup Projects* → *Multiple startup projects* →
   đặt `TutorMatch.Api`, `web-admin`, `web-user` = **Start**).
3. **F5** → mở Scalar UI `https://localhost:7001/scalar`, web-admin `:3000`, web-user `:3001`.

### Dòng lệnh
```powershell
dotnet run --project backend/src/Bootstrapper/TutorMatch.Api --launch-profile https
cd frontend/web-user; npm run dev
```

## Endpoint nền tảng

| URL | Mô tả |
|---|---|
| `GET /health` | App còn sống |
| `GET /health/ready` | Kết nối được SQL Server |
| `GET /api/v1/system/info` | Danh sách module đã nạp |
| `/scalar` · `/openapi/v1.json` | Tài liệu API (chỉ môi trường Development) |

Frontend gọi đường dẫn tương đối `/api/...`; Vite dev server proxy sang `https://localhost:7001` (đổi bằng
`API_PROXY_TARGET` trong `.env.local`).

## Kiểm thử

```powershell
dotnet test TutorMatch.slnx
```
- **UnitTests**: Result, Specification, Mediator pipeline, interceptor audit/soft delete/domain events.
- **ArchitectureTests**: Dependency Rule (Domain không phụ thuộc EF/ASP.NET), module không tham chiếu
  nội bộ module khác, module chỉ public lớp `XxxModule`, mỗi module có schema riêng.
- **IntegrationTests**: khởi động host trong bộ nhớ, gọi health/system/openapi.

## Thêm một tính năng vào module (quy ước)

```
Modules/Catalog/TutorMatch.Modules.Catalog/
├── Domain/         Subject.cs (AggregateRoot), SubjectStatus.cs, Events/, Specifications/
├── Application/    Subjects/CreateSubject/{CreateSubjectCommand, Handler, Validator}.cs
├── Infrastructure/ CatalogDbContext.cs, Configurations/, Repositories/, Migrations/
└── Api/            SubjectsController.cs  (kế thừa ApiControllerBase, chỉ gọi Sender.Send)
```
