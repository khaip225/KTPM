using TutorMatch.Application.Abstractions.Events;

namespace TutorMatch.Modules.Profiles.Contracts;

/// <summary>
/// Service contract (SOA) của module Profiles: các module khác chỉ được gọi Profiles qua interface này
/// hoặc lắng nghe integration event bên dưới — không truy cập DB/class nội bộ.
/// </summary>
public interface IProfilesModuleApi
{
    Task<UserSummary?> GetUserAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>Số gia sư đang dạy mỗi môn (dùng cho màn quản lý môn học).</summary>
    Task<IReadOnlyDictionary<long, int>> CountTutorsBySubjectAsync(
        IReadOnlyCollection<long> subjectIds, CancellationToken cancellationToken = default);

    /// <summary>FR-KYC-04: gia sư phải hoàn tất KYC mới được nhận lớp.</summary>
    Task<bool> IsTutorKycVerifiedAsync(long userId, CancellationToken cancellationToken = default);
}

public sealed record UserSummary(long Id, string FullName, string? AvatarUrl, string Role);

/// <summary>Phát khi admin duyệt KYC (FR-KYC-03) — Notification (Phase 3) sẽ báo cho gia sư.</summary>
public sealed record TutorKycApprovedIntegrationEvent(long TutorUserId) : IntegrationEvent;

/// <summary>Phát khi admin từ chối KYC kèm lý do.</summary>
public sealed record TutorKycRejectedIntegrationEvent(long TutorUserId, string Reason) : IntegrationEvent;
