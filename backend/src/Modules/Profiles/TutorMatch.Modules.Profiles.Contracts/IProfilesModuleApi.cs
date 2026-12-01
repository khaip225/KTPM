using TutorMatch.Application.Abstractions.Events;

namespace TutorMatch.Modules.Profiles.Contracts;

/// <summary>
/// Service contract (SOA) của module Profiles: các module khác chỉ được gọi Profiles qua interface này
/// hoặc lắng nghe integration event bên dưới — không truy cập DB/class nội bộ.
/// </summary>
public interface IProfilesModuleApi
{
    Task<UserSummary?> GetUserAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>Lấy thông tin hiển thị của nhiều người dùng một lúc (tránh gọi N lần).</summary>
    Task<IReadOnlyDictionary<long, UserSummary>> GetUsersAsync(
        IReadOnlyCollection<long> userIds, CancellationToken cancellationToken = default);

    /// <summary>Số gia sư đang dạy mỗi môn (dùng cho màn quản lý môn học).</summary>
    Task<IReadOnlyDictionary<long, int>> CountTutorsBySubjectAsync(
        IReadOnlyCollection<long> subjectIds, CancellationToken cancellationToken = default);

    /// <summary>FR-KYC-04: gia sư phải hoàn tất KYC mới được nhận lớp.</summary>
    Task<bool> IsTutorKycVerifiedAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>FR-MATCH-01: lọc gia sư theo tiêu chí (môn, giá, rating, kinh nghiệm...). Chưa xếp hạng.</summary>
    Task<IReadOnlyList<TutorCandidate>> SearchTutorsAsync(
        TutorSearchCriteria criteria, CancellationToken cancellationToken = default);

    Task<TutorCandidate?> GetTutorAsync(long tutorUserId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<long, TutorCandidate>> GetTutorsAsync(
        IReadOnlyCollection<long> tutorUserIds, CancellationToken cancellationToken = default);

    /// <summary>Id người dùng đang hoạt động theo vai trò (null = tất cả) — gửi thông báo hàng loạt FR-NOTI-02.</summary>
    Task<IReadOnlyList<long>> GetActiveUserIdsAsync(string? role, CancellationToken cancellationToken = default);

    Task<UserStats> GetUserStatsAsync(CancellationToken cancellationToken = default);
}

public sealed record UserStats(
    int TotalUsers,
    int Tutors,
    int Students,
    int Admins,
    int VerifiedTutors,
    int PendingKyc,
    IReadOnlyDictionary<string, int> NewUsersByMonth,
    IReadOnlyDictionary<string, int> UsersByDistrict);

public sealed record UserSummary(long Id, string FullName, string? AvatarUrl, string Role);

/// <summary>Tiêu chí lọc cứng khi tìm gia sư. Null = không lọc theo tiêu chí đó.</summary>
public sealed record TutorSearchCriteria(
    long? SubjectId = null,
    decimal? MinFee = null,
    decimal? MaxFee = null,
    decimal? MinRating = null,
    int? MinExperienceYears = null,
    /// <summary>"Online" hoặc "Offline" — gia sư dạy "Both" luôn khớp.</summary>
    string? TeachingMode = null,
    /// <summary>"Male" | "Female".</summary>
    string? Gender = null,
    string? Keyword = null,
    bool OnlyKycVerified = false,
    int Limit = 300);

/// <summary>Dữ liệu một gia sư để module Matching chấm điểm & hiển thị.</summary>
public sealed record TutorCandidate(
    long UserId,
    string FullName,
    string? AvatarUrl,
    string? Gender,
    string? Bio,
    string? Address,
    decimal? Latitude,
    decimal? Longitude,
    int ExperienceYears,
    decimal TeachingFee,
    decimal RatingAvg,
    int TotalReviews,
    decimal ResponseRate,
    bool TrustedBadge,
    bool IsKycVerified,
    string TeachingMode,
    string? EducationLevel,
    string? University,
    string? Major,
    IReadOnlyList<long> SubjectIds);

/// <summary>Phát khi admin duyệt KYC (FR-KYC-03) — Notification (Phase 3) sẽ báo cho gia sư.</summary>
public sealed record TutorKycApprovedIntegrationEvent(long TutorUserId) : IntegrationEvent;

/// <summary>Phát khi admin từ chối KYC kèm lý do.</summary>
public sealed record TutorKycRejectedIntegrationEvent(long TutorUserId, string Reason) : IntegrationEvent;
