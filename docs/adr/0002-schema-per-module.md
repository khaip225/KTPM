# ADR 0002 — Mỗi module một schema & DbContext

- **Trạng thái:** Chấp nhận

## Bối cảnh
Nếu mọi module dùng chung một DbContext/bảng, module này dễ join hoặc sửa thẳng dữ liệu module khác → ranh giới module
chỉ còn trên giấy.

## Quyết định
- Mỗi module có `XDbContext : ModuleDbContext` với schema riêng (`identity`, `matching`, `billing`, …), migration riêng
  (`Infrastructure/Migrations`), tên bảng/cột snake_case tự động.
- Không có khoá ngoại giữa schema; tham chiếu chéo chỉ bằng id (`tutor_user_id`, `class_id`…).
- Dữ liệu cần từ module khác lấy qua `IXModuleApi` (ví dụ Billing gọi `IClassroomModuleApi.CountSessionsAsync`) hoặc
  nhận qua integration event (ví dụ `ClassActivated` → Billing tạo hoa hồng).

## Hệ quả
- (+) Tách module ra database riêng không cần sửa nghiệp vụ.
- (−) Báo cáo tổng hợp không join SQL được → Analytics dùng Facade `SnapshotBuilder` gom số liệu từ contract các module.
