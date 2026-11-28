namespace TutorMatch.SharedKernel.Primitives;

/// <summary>
/// Entity có created_at / updated_at — được AuditableEntityInterceptor tự gán khi SaveChanges.
/// Setter để private/protected trong entity; interceptor gán qua EF ChangeTracker.
/// </summary>
public interface IAuditable
{
    DateTime CreatedAt { get; }

    DateTime UpdatedAt { get; }
}

/// <summary>
/// Soft Delete (định nghĩa trong SRS: "Disable thay vì xóa dữ liệu").
/// Khi Remove(), interceptor đổi thành UPDATE deleted_at; global query filter tự ẩn bản ghi đã xóa.
/// </summary>
public interface ISoftDeletable
{
    DateTime? DeletedAt { get; }
}
