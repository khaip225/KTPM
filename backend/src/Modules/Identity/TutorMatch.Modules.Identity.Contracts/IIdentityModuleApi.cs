using TutorMatch.Application.Abstractions.Events;

namespace TutorMatch.Modules.Identity.Contracts;

/// <summary>
/// Service contract (SOA) của module Identity: các module khác chỉ được gọi Identity qua interface này
/// hoặc lắng nghe integration event bên dưới — không truy cập DB/class nội bộ.
/// </summary>
public interface IIdentityModuleApi
{
    Task<AccountInfo?> GetAccountAsync(long accountId, CancellationToken cancellationToken = default);
}

/// <summary>Thông tin tài khoản công khai cho module khác (không bao giờ có password hash).</summary>
public sealed record AccountInfo(
    long Id,
    string Email,
    string Phone,
    string Role,
    string Status,
    bool EmailVerified,
    DateTime? LastLoginAt,
    DateTime CreatedAt);

/// <summary>Trạng thái tài khoản dạng chuỗi (giá trị ổn định của contract).</summary>
public static class AccountStatuses
{
    public const string Pending = "Pending";
    public const string Active = "Active";
    public const string Disabled = "Disabled";
    public const string Banned = "Banned";
}

/// <summary>Phát khi người dùng đăng ký (hoặc admin tạo tài khoản) — Profiles tạo hồ sơ tương ứng.</summary>
public sealed record AccountRegisteredIntegrationEvent(
    long AccountId, string Email, string Phone, string FullName, string Role, string Status) : IntegrationEvent;

/// <summary>Phát khi trạng thái tài khoản đổi (xác thực OTP, admin khoá/mở khoá).</summary>
public sealed record AccountStatusChangedIntegrationEvent(long AccountId, string Status) : IntegrationEvent;

/// <summary>Phát khi tài khoản bị xoá mềm.</summary>
public sealed record AccountDeletedIntegrationEvent(long AccountId) : IntegrationEvent;
