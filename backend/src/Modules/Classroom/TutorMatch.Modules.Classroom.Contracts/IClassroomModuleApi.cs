using TutorMatch.Application.Abstractions.Events;

namespace TutorMatch.Modules.Classroom.Contracts;

/// <summary>Service contract (SOA) của module Classroom.</summary>
public interface IClassroomModuleApi
{
    /// <summary>Có lớp ĐANG HỌC CHÍNH THỨC với nhau không — Chat mở khoá trao đổi SĐT (BR-01).</summary>
    Task<bool> HaveActiveClassAsync(long tutorUserId, long studentUserId, CancellationToken cancellationToken = default);

    Task<ClassInfo?> GetClassAsync(long classId, CancellationToken cancellationToken = default);

    /// <summary>Đếm buổi học (chưa huỷ) trong khoảng thời gian — Billing tính học phí kỳ / hoa hồng tháng đầu.</summary>
    Task<int> CountSessionsAsync(long classId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClassInfo>> GetClassesOfTutorAsync(long tutorUserId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClassInfo>> GetClassesOfStudentAsync(long studentUserId, CancellationToken cancellationToken = default);

    Task<ClassroomStats> GetStatsAsync(CancellationToken cancellationToken = default);

    Task<TutorTeachingStats> GetTutorStatsAsync(long tutorUserId, DateTime nowUtc, CancellationToken cancellationToken = default);
}

public sealed record ClassInfo(
    long Id, long TutorUserId, long StudentUserId, long SubjectId, string Status, decimal TuitionFee, DateTime? ConfirmedAt);

public sealed record ClassroomStats(
    int TotalClasses,
    IReadOnlyDictionary<string, int> ByStatus,
    IReadOnlyDictionary<long, int> ActiveBySubject,
    IReadOnlyDictionary<int, int> SessionsByHourOfDay,
    IReadOnlyDictionary<string, int> ClassesCreatedByMonth);

public sealed record TutorTeachingStats(
    int ActiveStudents,
    int ActiveClasses,
    int TotalClasses,
    IReadOnlyList<TodaySession> TodaySessions,
    IReadOnlyDictionary<string, decimal> TeachingHoursByMonth,
    int CompletedSessions,
    int CancelledSessions,
    IReadOnlyDictionary<int, int> SessionsByHourOfDay);

public sealed record TodaySession(long SessionId, long ClassId, long StudentUserId, long SubjectId, DateTime StartTime, DateTime EndTime, string Status);

/// <summary>Học viên xác nhận học chính thức → lớp ACTIVE. Billing tạo hoa hồng (FR-TRIAL-04).</summary>
public sealed record ClassActivatedIntegrationEvent(
    long ClassId, long TutorUserId, long StudentUserId, long SubjectId, decimal TuitionFee) : IntegrationEvent;

/// <summary>Lớp bị huỷ. Huỷ khi chưa học chính thức + lớp từ bài đăng → Matching mở lại bài (FR-MATCH-04).</summary>
public sealed record ClassCancelledIntegrationEvent(
    long ClassId,
    string SourceType,
    long SourceId,
    long TutorUserId,
    long StudentUserId,
    bool WasActive,
    long CancelledByUserId,
    string Reason) : IntegrationEvent;

/// <summary>Lớp được mở sau khi ghép cặp.</summary>
public sealed record ClassOpenedIntegrationEvent(long ClassId, long TutorUserId, long StudentUserId, bool IsTrial) : IntegrationEvent;

/// <summary>Buổi học bị huỷ / dời / thêm buổi bù (FR-NOTI-04: nghỉ học, học bù).</summary>
public sealed record SessionChangedIntegrationEvent(
    long ClassId, long TutorUserId, long StudentUserId, long ChangedByUserId, string ChangeType, DateTime StartTime) : IntegrationEvent;

/// <summary>Đến giờ nhắc lịch học (FR-SCHEDULE-02).</summary>
public sealed record SessionReminderDueIntegrationEvent(
    long SessionId, long ClassId, long TutorUserId, long StudentUserId, DateTime StartTime, string ReminderType) : IntegrationEvent;

public static class ReminderTypes
{
    public const string OneDay = "OneDay";
    public const string ThirtyMinutes = "ThirtyMinutes";
}

public static class SessionChangeTypes
{
    public const string Cancelled = "Cancelled";
    public const string Rescheduled = "Rescheduled";
    public const string Makeup = "Makeup";
    public const string Added = "Added";
}
