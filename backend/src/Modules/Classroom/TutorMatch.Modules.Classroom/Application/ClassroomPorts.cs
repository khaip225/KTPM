using TutorMatch.Modules.Classroom.Domain;
using TutorMatch.SharedKernel.Paging;
using TutorMatch.SharedKernel.Persistence;

namespace TutorMatch.Modules.Classroom.Application;

internal interface IClassroomUnitOfWork : IUnitOfWork;

internal interface IClassRepository : IRepository<TutorClass>
{
    Task<bool> ExistsForSourceAsync(string sourceType, long sourceId, CancellationToken cancellationToken);

    /// <summary>Gia sư đã có buổi dạy ở lớp KHÁC trùng khung giờ chưa (quy tắc xuyên aggregate).</summary>
    Task<bool> TutorHasConflictAsync(long tutorUserId, IReadOnlyList<TimeSlot> slots, long excludeClassId, CancellationToken cancellationToken);

    /// <summary>Lớp có buổi học sắp diễn ra cần gửi nhắc (FR-SCHEDULE-02).</summary>
    Task<IReadOnlyList<TutorClass>> GetWithDueRemindersAsync(DateTime now, CancellationToken cancellationToken);
}

/// <summary>CQRS — phía đọc của Classroom.</summary>
internal interface IClassroomReadService
{
    Task<IReadOnlyList<ClassSummaryDto>> GetClassesForUserAsync(long userId, CancellationToken cancellationToken);

    Task<ClassDetailDto?> GetClassDetailAsync(long classId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ScheduleItemDto>> GetScheduleAsync(long userId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    Task<PagedResult<ClassSummaryDto>> GetClassesForAdminAsync(string? status, PageRequest page, CancellationToken cancellationToken);
}

// ------------------------------- DTOs -------------------------------
internal sealed record PersonDto(long Id, string FullName, string? AvatarUrl);

internal sealed record SessionDto(
    long Id,
    long ClassId,
    DateTime StartTime,
    DateTime EndTime,
    string Status,
    string? Note,
    bool IsMakeup,
    long? MakeupOfSessionId,
    string? CancelReason);

internal sealed record ClassSummaryDto(
    long Id,
    long SubjectId,
    string SubjectName,
    PersonDto Tutor,
    PersonDto Student,
    decimal TuitionFee,
    string TeachingMode,
    string? Address,
    string Status,
    int TrialSessions,
    string SourceType,
    DateOnly StartDate,
    DateOnly? EndDate,
    DateTime CreatedAt,
    DateTime? ConfirmedAt,
    string? CancelReason,
    int TotalSessions,
    int CompletedSessions,
    SessionDto? NextSession);

internal sealed record ClassDetailDto(ClassSummaryDto Class, string? ScheduleNote, IReadOnlyList<SessionDto> Sessions);

/// <summary>Một buổi học trên lịch tổng hợp của người dùng (FR-SCHEDULE-04: đồng bộ cả 2 bên).</summary>
internal sealed record ScheduleItemDto(
    long SessionId,
    long ClassId,
    string SubjectName,
    PersonDto Counterpart,
    string TeachingMode,
    string? Address,
    DateTime StartTime,
    DateTime EndTime,
    string Status,
    bool IsMakeup,
    string ClassStatus);
