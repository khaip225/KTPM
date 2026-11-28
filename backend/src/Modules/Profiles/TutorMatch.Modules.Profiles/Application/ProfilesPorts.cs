using TutorMatch.Modules.Profiles.Domain;
using TutorMatch.SharedKernel.Paging;
using TutorMatch.SharedKernel.Persistence;

namespace TutorMatch.Modules.Profiles.Application;

internal interface IProfilesUnitOfWork : IUnitOfWork;

internal interface IUserProfileRepository : IRepository<UserProfile>
{
    Task<bool> ExistsAsync(long id, CancellationToken cancellationToken);
}

internal interface ITutorProfileRepository : IRepository<TutorProfile>
{
    Task<TutorProfile?> GetByUserIdAsync(long userId, CancellationToken cancellationToken);
}

internal interface IStudentProfileRepository : IRepository<StudentProfile>
{
    Task<StudentProfile?> GetByUserIdAsync(long userId, CancellationToken cancellationToken);
}

internal interface IAdminProfileRepository : IRepository<AdminProfile>
{
    Task<bool> ExistsForUserAsync(long userId, CancellationToken cancellationToken);
}

internal interface IKycDocumentRepository : IRepository<KycDocument>
{
    Task<IReadOnlyList<KycDocument>> GetForTutorAsync(long userId, KycDocumentStatus? status, CancellationToken cancellationToken);
}

/// <summary>CQRS — phía đọc của module Profiles.</summary>
internal interface IProfilesReadService
{
    Task<MyProfileDto?> GetProfileAsync(long userId, CancellationToken cancellationToken);

    Task<PagedResult<AdminUserListItemDto>> GetUsersAsync(UserFilter filter, PageRequest page, CancellationToken cancellationToken);

    Task<IReadOnlyList<KycRequestDto>> GetKycRequestsAsync(KycStatus? status, CancellationToken cancellationToken);
}

internal sealed record UserFilter(string? Role, string? Status, string? Search);

// ------------------------------- DTOs -------------------------------
internal sealed record SubjectRefDto(long Id, string Name);

internal sealed record KycDocumentDto(
    long Id, string DocumentType, string FileUrl, string FileName, string Status, string? AdminNote, DateTime CreatedAt);

internal sealed record TutorProfileDto(
    int ExperienceYears,
    decimal TeachingFee,
    string? EducationLevel,
    string? University,
    string? Major,
    string TeachingMode,
    decimal RatingAvg,
    int TotalReviews,
    bool TrustedBadge,
    bool IsKycVerified,
    string KycStatus,
    string? KycRejectReason,
    IReadOnlyList<SubjectRefDto> Subjects,
    IReadOnlyList<KycDocumentDto> KycDocuments);

internal sealed record StudentProfileDto(
    string Grade,
    string? ParentName,
    string? ParentPhone,
    string? LearningGoal,
    decimal? BudgetMin,
    decimal? BudgetMax,
    IReadOnlyList<SubjectRefDto> Subjects);

/// <summary>Hồ sơ đầy đủ của người dùng đang đăng nhập (GET /me) — cũng dùng cho màn chi tiết của admin.</summary>
internal sealed record MyProfileDto(
    long Id,
    string Email,
    string Phone,
    string Role,
    string AccountStatus,
    string FullName,
    string? Gender,
    DateOnly? BirthDate,
    string? AvatarUrl,
    string? Address,
    decimal? Latitude,
    decimal? Longitude,
    string? Bio,
    DateTime CreatedAt,
    TutorProfileDto? Tutor,
    StudentProfileDto? Student)
{
    /// <summary>Chỉ admin thấy (null với GET /me).</summary>
    public string? AdminNote { get; init; }

    public DateTime? LastLoginAt { get; init; }

    public bool? EmailVerified { get; init; }
}

internal sealed record AdminUserListItemDto(
    long Id,
    string FullName,
    string Email,
    string Phone,
    string Role,
    string Status,
    string? AvatarUrl,
    string? Gender,
    string? Address,
    DateTime CreatedAt,
    string? Grade,
    string? ParentName,
    bool? IsKycVerified);

internal sealed record KycRequestDto(
    long TutorUserId,
    string FullName,
    string? AvatarUrl,
    string Email,
    string Phone,
    string? University,
    string? Major,
    string Status,
    DateTime? SubmittedAt,
    string? RejectReason,
    IReadOnlyList<KycDocumentDto> Documents);
