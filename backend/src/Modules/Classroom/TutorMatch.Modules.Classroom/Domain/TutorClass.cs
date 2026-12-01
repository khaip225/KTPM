using TutorMatch.SharedKernel.Events;
using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Classroom.Domain;

internal enum SessionStatus
{
    Upcoming,
    Completed,
    Cancelled,
}

/// <summary>Một khung giờ học (UTC).</summary>
internal readonly record struct TimeSlot(DateTime Start, DateTime End)
{
    public bool Overlaps(TimeSlot other) => Start < other.End && other.Start < End;
}

/// <summary>
/// Lớp học (bảng classes — UC06, FR-TRIAL, FR-SCHEDULE). Aggregate Root chứa các buổi học (schedules)
/// để giữ quy tắc: không trùng giờ trong lớp, giới hạn số buổi khi học thử, chỉ xếp lịch khi lớp còn hiệu lực.
/// </summary>
internal sealed class TutorClass : AggregateRoot, IAuditable
{
    public static readonly TimeSpan MinSessionLength = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan MaxSessionLength = TimeSpan.FromHours(4);

    private readonly List<ClassSession> _sessions = [];

    private TutorClass()
    {
    }

    public long TutorUserId { get; private set; }

    public long StudentUserId { get; private set; }

    public long SubjectId { get; private set; }

    /// <summary>Nguồn ghép cặp: "Post" (bài đăng) hoặc "Request" (đặt lịch trực tiếp).</summary>
    public string SourceType { get; private set; } = string.Empty;

    public long SourceId { get; private set; }

    /// <summary>Học phí mỗi buổi (VNĐ).</summary>
    public decimal TuitionFee { get; private set; }

    public string TeachingMode { get; private set; } = string.Empty;

    public string? Address { get; private set; }

    public string? ScheduleNote { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public ClassStatus Status { get; private set; }

    /// <summary>Số buổi học thử tối đa (FR-TRIAL-01: 1–2 buổi).</summary>
    public int TrialSessions { get; private set; }

    public DateTime? ConfirmedAt { get; private set; }

    public string? CancelReason { get; private set; }

    public long? CancelledByUserId { get; private set; }

    public DateTime? CancelledAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<ClassSession> Sessions => _sessions.AsReadOnly();

    private ClassState State => ClassState.For(Status);

    public static TutorClass Open(
        string sourceType, long sourceId, long tutorUserId, long studentUserId, long subjectId, decimal tuitionFee,
        string teachingMode, string? address, string? scheduleNote, bool withTrial, DateTime now) => new()
        {
            SourceType = sourceType,
            SourceId = sourceId,
            TutorUserId = tutorUserId,
            StudentUserId = studentUserId,
            SubjectId = subjectId,
            TuitionFee = tuitionFee,
            TeachingMode = teachingMode,
            Address = address,
            ScheduleNote = scheduleNote,
            StartDate = DateOnly.FromDateTime(now),
            // FR-TRIAL-02: có học thử → TRIAL thay vì ACTIVE ngay.
            Status = withTrial ? ClassStatus.Trial : ClassStatus.Pending,
            TrialSessions = withTrial ? 2 : 0,
        };

    public bool IsParticipant(long userId) => userId == TutorUserId || userId == StudentUserId;

    // =================== Vòng đời lớp (uỷ quyền cho State) ===================

    /// <summary>FR-TRIAL-03: học viên xác nhận học chính thức → ACTIVE, kích hoạt tính hoa hồng (FR-TRIAL-04).</summary>
    public Result Confirm(long studentUserId, DateTime now)
    {
        if (studentUserId != StudentUserId) return ClassErrors.OnlyStudent;

        var next = State.Confirm();
        if (next.IsFailure) return next.Error;

        Status = next.Value;
        ConfirmedAt = now;
        Raise(new ClassActivatedDomainEvent(this));
        return Result.Success();
    }

    /// <summary>FR-TRIAL-03: học viên không học tiếp sau học thử → CANCELLED.</summary>
    public Result DeclineTrial(long studentUserId, string? reason, DateTime now)
    {
        if (studentUserId != StudentUserId) return ClassErrors.OnlyStudent;

        var next = State.DeclineTrial();
        if (next.IsFailure) return next.Error;

        Terminate(next.Value, studentUserId, reason ?? "Không tiếp tục sau học thử", now, wasActive: false);
        return Result.Success();
    }

    /// <summary>UC06.6: gia sư hoặc học viên huỷ lớp.</summary>
    public Result Cancel(long userId, string reason, DateTime now)
    {
        if (!IsParticipant(userId)) return ClassErrors.NotParticipant;

        var wasActive = Status == ClassStatus.Active;
        var next = State.Cancel();
        if (next.IsFailure) return next.Error;

        Terminate(next.Value, userId, reason, now, wasActive);
        return Result.Success();
    }

    /// <summary>UC06.5: gia sư kết thúc lớp.</summary>
    public Result Complete(long tutorUserId, DateTime now)
    {
        if (tutorUserId != TutorUserId) return ClassErrors.OnlyTutor;
        if (_sessions.Any(s => s.Status == SessionStatus.Upcoming && s.StartTime > now)) return ClassErrors.HasUpcomingSessions;

        var next = State.Complete();
        if (next.IsFailure) return next.Error;

        Status = next.Value;
        EndDate = DateOnly.FromDateTime(now);
        return Result.Success();
    }

    private void Terminate(ClassStatus status, long byUserId, string reason, DateTime now, bool wasActive)
    {
        Status = status;
        CancelReason = reason.Trim();
        CancelledByUserId = byUserId;
        CancelledAt = now;
        EndDate = DateOnly.FromDateTime(now);
        foreach (var session in _sessions.Where(s => s.Status == SessionStatus.Upcoming && s.StartTime > now))
            session.Cancel("Lớp đã kết thúc / huỷ");

        Raise(new ClassCancelledDomainEvent(this, wasActive));
    }

    // =================== Lịch học (FR-SCHEDULE) ===================

    /// <summary>FR-SCHEDULE-01: gia sư tạo một hoặc nhiều buổi học.</summary>
    public Result<IReadOnlyList<ClassSession>> AddSessions(long tutorUserId, IReadOnlyList<TimeSlot> slots, string? note, DateTime now)
    {
        if (tutorUserId != TutorUserId) return ClassErrors.OnlyTutor;
        if (!State.CanSchedule) return ClassErrors.CannotSchedule;
        if (slots.Count == 0) return ClassErrors.NoSlots;

        var check = ValidateSlots(slots, now, ignoreSessionId: null);
        if (check.IsFailure) return check.Error;

        // Học thử chỉ tối đa TrialSessions buổi.
        if (Status == ClassStatus.Trial && ActiveSessionCount() + slots.Count > TrialSessions)
            return ClassErrors.TrialLimit(TrialSessions);

        var created = slots.Select(slot => ClassSession.Schedule(slot, note, makeupOfSessionId: null)).ToList();
        _sessions.AddRange(created);
        return created;
    }

    /// <summary>FR-SCHEDULE-03: đổi giờ một buổi chưa diễn ra.</summary>
    public Result Reschedule(long tutorUserId, long sessionId, TimeSlot slot, DateTime now)
    {
        if (tutorUserId != TutorUserId) return ClassErrors.OnlyTutor;
        if (!State.CanSchedule) return ClassErrors.CannotSchedule;

        var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
        if (session is null) return ClassErrors.SessionNotFound;
        if (session.Status != SessionStatus.Upcoming || session.StartTime <= now) return ClassErrors.SessionLocked;

        var check = ValidateSlots([slot], now, ignoreSessionId: sessionId);
        if (check.IsFailure) return check;

        session.MoveTo(slot);
        return Result.Success();
    }

    /// <summary>FR-SCHEDULE-03: huỷ một buổi (nghỉ học).</summary>
    public Result CancelSession(long userId, long sessionId, string reason, DateTime now)
    {
        if (!IsParticipant(userId)) return ClassErrors.NotParticipant;

        var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
        if (session is null) return ClassErrors.SessionNotFound;
        if (session.Status != SessionStatus.Upcoming || session.StartTime <= now) return ClassErrors.SessionLocked;

        session.Cancel(reason);
        return Result.Success();
    }

    /// <summary>FR-SCHEDULE-03: tạo buổi học bù cho buổi đã huỷ.</summary>
    public Result<ClassSession> AddMakeupSession(long tutorUserId, long cancelledSessionId, TimeSlot slot, DateTime now)
    {
        if (tutorUserId != TutorUserId) return ClassErrors.OnlyTutor;
        if (!State.CanSchedule) return ClassErrors.CannotSchedule;

        var original = _sessions.FirstOrDefault(s => s.Id == cancelledSessionId);
        if (original is null) return ClassErrors.SessionNotFound;
        if (original.Status != SessionStatus.Cancelled) return ClassErrors.MakeupRequiresCancelled;
        if (_sessions.Any(s => s.MakeupOfSessionId == cancelledSessionId && s.Status != SessionStatus.Cancelled))
            return ClassErrors.MakeupExists;

        var check = ValidateSlots([slot], now, ignoreSessionId: null);
        if (check.IsFailure) return check.Error;

        var makeup = ClassSession.Schedule(slot, $"Học bù cho buổi {original.StartTime:dd/MM}", cancelledSessionId);
        _sessions.Add(makeup);
        return makeup;
    }

    /// <summary>Gia sư đánh dấu đã dạy xong buổi học (dùng cho tỷ lệ chuyên cần — FR-DASH-TUTOR-02).</summary>
    public Result CompleteSession(long tutorUserId, long sessionId, DateTime now)
    {
        if (tutorUserId != TutorUserId) return ClassErrors.OnlyTutor;

        var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
        if (session is null) return ClassErrors.SessionNotFound;
        if (session.Status != SessionStatus.Upcoming) return ClassErrors.SessionLocked;
        if (session.StartTime > now) return ClassErrors.SessionNotStarted;

        session.MarkCompleted();
        return Result.Success();
    }

    private int ActiveSessionCount() => _sessions.Count(s => s.Status != SessionStatus.Cancelled);

    private Result ValidateSlots(IReadOnlyList<TimeSlot> slots, DateTime now, long? ignoreSessionId)
    {
        foreach (var slot in slots)
        {
            if (slot.End <= slot.Start) return ClassErrors.InvalidSlot;
            var length = slot.End - slot.Start;
            if (length < MinSessionLength || length > MaxSessionLength) return ClassErrors.InvalidLength;
            if (slot.Start <= now) return ClassErrors.SlotInPast;
        }

        for (var i = 0; i < slots.Count; i++)
        for (var j = i + 1; j < slots.Count; j++)
            if (slots[i].Overlaps(slots[j])) return ClassErrors.Overlap(slots[i].Start);

        var existing = _sessions.Where(s => s.Status != SessionStatus.Cancelled && s.Id != ignoreSessionId).Select(s => s.Slot);
        var clash = slots.FirstOrDefault(slot => existing.Any(slot.Overlaps));
        return clash == default ? Result.Success() : ClassErrors.Overlap(clash.Start);
    }
}

/// <summary>Một buổi học (bảng schedules).</summary>
internal sealed class ClassSession : Entity
{
    private ClassSession()
    {
    }

    public long ClassId { get; private set; }

    public DateTime StartTime { get; private set; }

    public DateTime EndTime { get; private set; }

    public SessionStatus Status { get; private set; }

    public string? Note { get; private set; }

    /// <summary>Buổi học bù cho buổi đã huỷ nào (SRS: trạng thái MAKEUP).</summary>
    public long? MakeupOfSessionId { get; private set; }

    public bool IsMakeup => MakeupOfSessionId is not null;

    public string? CancelReason { get; private set; }

    /// <summary>Đã gửi nhắc trước 1 ngày / 30 phút (FR-SCHEDULE-02) — tránh nhắc trùng.</summary>
    public DateTime? Reminder1DaySentAt { get; private set; }

    public DateTime? Reminder30MinSentAt { get; private set; }

    public TimeSlot Slot => new(StartTime, EndTime);

    public static ClassSession Schedule(TimeSlot slot, string? note, long? makeupOfSessionId) => new()
    {
        StartTime = slot.Start,
        EndTime = slot.End,
        Status = SessionStatus.Upcoming,
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        MakeupOfSessionId = makeupOfSessionId,
    };

    public void MoveTo(TimeSlot slot)
    {
        StartTime = slot.Start;
        EndTime = slot.End;
        Reminder1DaySentAt = null;
        Reminder30MinSentAt = null;
    }

    public void Cancel(string reason)
    {
        Status = SessionStatus.Cancelled;
        CancelReason = reason.Trim();
    }

    public void MarkCompleted() => Status = SessionStatus.Completed;

    /// <summary>Đánh dấu đã nhắc: trước 1 ngày (oneDay = true) hoặc trước 30 phút.</summary>
    public void MarkReminded(bool oneDay, DateTime now)
    {
        if (oneDay) Reminder1DaySentAt = now;
        else Reminder30MinSentAt = now;
    }
}

internal sealed record ClassActivatedDomainEvent(TutorClass Class) : DomainEvent;

internal sealed record ClassCancelledDomainEvent(TutorClass Class, bool WasActive) : DomainEvent;

internal static class ClassErrors
{
    public static readonly Error ClassNotFound = Error.NotFound("Class.NotFound", "Không tìm thấy lớp học.");
    public static readonly Error NotParticipant = Error.Forbidden("Class.NotParticipant", "Bạn không thuộc lớp học này.");
    public static readonly Error OnlyStudent = Error.Forbidden("Class.OnlyStudent", "Chỉ học viên của lớp mới thực hiện được thao tác này.");
    public static readonly Error OnlyTutor = Error.Forbidden("Class.OnlyTutor", "Chỉ gia sư của lớp mới thực hiện được thao tác này.");
    public static readonly Error CannotSchedule = Error.Conflict("Class.CannotSchedule", "Lớp đã kết thúc hoặc bị huỷ, không thể xếp lịch.");
    public static readonly Error HasUpcomingSessions = Error.Conflict("Class.HasUpcoming", "Lớp còn buổi học sắp tới, hãy huỷ hoặc dạy xong trước khi kết thúc lớp.");
    public static readonly Error NoSlots = Error.Validation("Schedule.NoSlots", "Chưa chọn buổi học nào.");
    public static readonly Error InvalidSlot = Error.Validation("Schedule.InvalidSlot", "Giờ kết thúc phải sau giờ bắt đầu.");
    public static readonly Error InvalidLength = Error.Validation("Schedule.InvalidLength", "Mỗi buổi học dài từ 30 phút đến 4 giờ.");
    public static readonly Error SlotInPast = Error.Validation("Schedule.InPast", "Không thể xếp lịch vào thời điểm đã qua.");
    public static Error Overlap(DateTime start) =>
        Error.Conflict("Schedule.Overlap", $"Buổi học lúc {start.ToLocalTime():HH:mm dd/MM/yyyy} bị trùng lịch.");
    public static Error TrialLimit(int max) =>
        Error.Conflict("Schedule.TrialLimit", $"Giai đoạn học thử chỉ được tối đa {max} buổi. Hãy để học viên xác nhận học chính thức trước.");
    public static readonly Error SessionNotFound = Error.NotFound("Schedule.NotFound", "Không tìm thấy buổi học.");
    public static readonly Error SessionLocked = Error.Conflict("Schedule.Locked", "Buổi học đã diễn ra, đã huỷ hoặc đã hoàn thành.");
    public static readonly Error SessionNotStarted = Error.Conflict("Schedule.NotStarted", "Buổi học chưa bắt đầu.");
    public static readonly Error MakeupRequiresCancelled = Error.Conflict("Schedule.MakeupInvalid", "Chỉ tạo buổi bù cho buổi đã huỷ.");
    public static readonly Error MakeupExists = Error.Conflict("Schedule.MakeupExists", "Buổi này đã có buổi học bù.");
    public static readonly Error TutorBusy = Error.Conflict("Schedule.TutorBusy", "Bạn đã có buổi dạy ở lớp khác trùng khung giờ này.");
}
