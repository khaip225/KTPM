using TutorMatch.Modules.Matching.Domain;
using TutorMatch.SharedKernel.Paging;
using TutorMatch.SharedKernel.Persistence;

namespace TutorMatch.Modules.Matching.Application;

internal interface IMatchingUnitOfWork : IUnitOfWork;

internal interface IStudentPostRepository : IRepository<StudentPost>
{
    /// <summary>Bài OPEN đã quá hạn, chưa có ai ứng tuyển (BR-02).</summary>
    Task<IReadOnlyList<StudentPost>> GetExpirableAsync(DateTime now, int batchSize, CancellationToken cancellationToken);
}

internal interface IClassRequestRepository : IRepository<ClassRequest>
{
    Task<bool> HasPendingAsync(long studentUserId, long tutorUserId, CancellationToken cancellationToken);
}

internal interface IMatchingLogRepository : IRepository<MatchingLog>;

/// <summary>CQRS — phía đọc của Matching (tự lấy tên người dùng/môn học qua contract của Profiles, Catalog).</summary>
internal interface IMatchingReadService
{
    Task<IReadOnlyList<PostDto>> GetStudentPostsAsync(long studentUserId, CancellationToken cancellationToken);

    Task<PostDetailDto?> GetPostDetailAsync(long postId, long? viewerUserId, bool viewerIsAdmin, CancellationToken cancellationToken);

    Task<PagedResult<PostDto>> BrowseOpenPostsAsync(PostBrowseFilter filter, long tutorUserId, PageRequest page, CancellationToken cancellationToken);

    Task<IReadOnlyList<MyApplicationDto>> GetTutorApplicationsAsync(long tutorUserId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ClassRequestDto>> GetClassRequestsAsync(long userId, bool asTutor, CancellationToken cancellationToken);

    Task<ClassRequestDto?> GetClassRequestAsync(long requestId, CancellationToken cancellationToken);

    Task<PagedResult<PostDto>> GetPostsForAdminAsync(string? status, string? search, PageRequest page, CancellationToken cancellationToken);
}

internal sealed record PostBrowseFilter(long? SubjectId, string? TeachingMode, decimal? MinFee, string? Search);

// ------------------------------- DTOs -------------------------------
internal sealed record PersonDto(long Id, string FullName, string? AvatarUrl);

internal sealed record SubjectRefDto(long Id, string Name);

internal sealed record PostDto(
    long Id,
    string Title,
    string Description,
    long SubjectId,
    string SubjectName,
    decimal? PreferredFee,
    string? ScheduleNote,
    string? GradeLevel,
    string? Address,
    string TeachingMode,
    bool WantsTrial,
    string Status,
    string? ModerationNote,
    DateTime ExpiresAt,
    DateTime CreatedAt,
    int ApplicationCount,
    PersonDto Student,
    PersonDto? MatchedTutor,
    /// <summary>Trạng thái đơn của gia sư đang xem (null nếu chưa ứng tuyển / không phải gia sư).</summary>
    string? MyApplicationStatus);

internal sealed record ApplicantDto(
    long Id,
    long TutorUserId,
    string FullName,
    string? AvatarUrl,
    decimal RatingAvg,
    int TotalReviews,
    bool TrustedBadge,
    int ExperienceYears,
    decimal TeachingFee,
    string? Message,
    decimal? ProposedFee,
    string Status,
    DateTime AppliedAt);

internal sealed record PostDetailDto(PostDto Post, IReadOnlyList<ApplicantDto> Applications);

internal sealed record MyApplicationDto(long ApplicationId, string Status, decimal? ProposedFee, string? Message, DateTime AppliedAt, PostDto Post);

internal sealed record ClassRequestDto(
    long Id,
    PersonDto Student,
    PersonDto Tutor,
    long SubjectId,
    string SubjectName,
    string? Message,
    string? ProposedSchedule,
    string TeachingMode,
    string? Address,
    decimal ProposedFee,
    bool IsTrial,
    string Status,
    string? RejectReason,
    DateTime CreatedAt,
    DateTime? RespondedAt);

internal sealed record TutorCardDto(
    long UserId,
    string FullName,
    string? AvatarUrl,
    string? Gender,
    string? Bio,
    string? Address,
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
    IReadOnlyList<SubjectRefDto> Subjects,
    decimal MatchScore,
    decimal? DistanceKm,
    IReadOnlyDictionary<string, decimal> ScoreBreakdown);
