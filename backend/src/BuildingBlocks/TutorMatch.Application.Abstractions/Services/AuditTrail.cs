namespace TutorMatch.Application.Abstractions.Services;

/// <summary>
/// Ghi nhật ký thao tác (bảng system_logs). Module Analytics hiện thực; AuditBehavior tự gọi cho mọi Command thành công.
/// Không bắt buộc: nếu không module nào đăng ký, pipeline bỏ qua.
/// </summary>
public interface IAuditTrail
{
    Task RecordAsync(AuditEntry entry, CancellationToken cancellationToken = default);
}

public sealed record AuditEntry(long? UserId, string Action, string Module, string? Description, string? IpAddress);

/// <summary>Thông tin request hiện tại (IP) — tách khỏi HttpContext để tầng Application không phụ thuộc ASP.NET.</summary>
public interface IRequestContext
{
    string? IpAddress { get; }
}
