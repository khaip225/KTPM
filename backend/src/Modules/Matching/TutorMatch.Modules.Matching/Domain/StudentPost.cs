using TutorMatch.SharedKernel.Events;
using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Matching.Domain;

internal enum PostStatus
{
    /// <summary>Bị bộ lọc nội dung giữ lại, chờ admin duyệt (FR-MOD-03).</summary>
    PendingReview,
    Open,
    Matched,
    Expired,
    Closed,
    Cancelled,
}

internal enum TeachingMode
{
    Online,
    Offline,
    Both,
}

internal enum ApplicationStatus
{
    Pending,
    Accepted,
    Rejected,
    Withdrawn,
}

/// <summary>
/// Bài đăng tìm gia sư (FR-POST-01) — Aggregate Root quản lý luôn các đơn ứng tuyển của gia sư
/// để giữ đúng quy tắc BR-02: chấp nhận 1 gia sư → bài MATCHED, các đơn khác tự động bị từ chối.
/// </summary>
internal sealed class StudentPost : AggregateRoot, IAuditable
{
    public const int TitleMaxLength = 255;
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);

    private readonly List<TutorApplication> _applications = [];

    private StudentPost()
    {
    }

    public long StudentUserId { get; private set; }

    public long SubjectId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    /// <summary>Học phí mong muốn (VNĐ / buổi).</summary>
    public decimal? PreferredFee { get; private set; }

    public string? ScheduleNote { get; private set; }

    public string? GradeLevel { get; private set; }

    public string? Address { get; private set; }

    public decimal? Latitude { get; private set; }

    public decimal? Longitude { get; private set; }

    public TeachingMode TeachingMode { get; private set; }

    /// <summary>Muốn học thử trước (FR-TRIAL-01).</summary>
    public bool WantsTrial { get; private set; } = true;

    public PostStatus Status { get; private set; }

    /// <summary>Lý do bị giữ lại / bị từ chối kiểm duyệt.</summary>
    public string? ModerationNote { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public long? MatchedTutorUserId { get; private set; }

    public DateTime? MatchedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<TutorApplication> Applications => _applications.AsReadOnly();

    public static StudentPost Create(
        long studentUserId, long subjectId, string title, string description, decimal? preferredFee, string? scheduleNote,
        string? gradeLevel, string? address, decimal? latitude, decimal? longitude, TeachingMode mode, bool wantsTrial,
        IReadOnlyList<string> moderationReasons, DateTime now)
    {
        var flagged = moderationReasons.Count > 0;
        return new StudentPost
        {
            StudentUserId = studentUserId,
            SubjectId = subjectId,
            Title = title.Trim(),
            Description = description.Trim(),
            PreferredFee = preferredFee,
            ScheduleNote = Clean(scheduleNote),
            GradeLevel = Clean(gradeLevel),
            Address = Clean(address),
            Latitude = latitude,
            Longitude = longitude,
            TeachingMode = mode,
            WantsTrial = wantsTrial,
            // FR-MOD-03: nội dung rủi ro → tạm ẩn chờ duyệt; nội dung sạch → đăng ngay.
            Status = flagged ? PostStatus.PendingReview : PostStatus.Open,
            ModerationNote = flagged ? string.Join("; ", moderationReasons) : null,
            ExpiresAt = now.Add(Lifetime),
        };
    }

    public bool IsOwnedBy(long userId) => StudentUserId == userId;

    // ----------------------- Kiểm duyệt (admin) -----------------------
    public Result Approve(DateTime now)
    {
        if (Status != PostStatus.PendingReview) return MatchingErrors.PostNotPendingReview;
        Status = PostStatus.Open;
        ExpiresAt = now.Add(Lifetime);
        return Result.Success();
    }

    public Result RejectByModerator(string reason)
    {
        if (Status != PostStatus.PendingReview) return MatchingErrors.PostNotPendingReview;
        Status = PostStatus.Closed;
        ModerationNote = reason.Trim();
        return Result.Success();
    }

    // ----------------------- Gia sư ứng tuyển (FR-POST-03) -----------------------
    public Result<TutorApplication> Apply(long tutorUserId, string? message, decimal? proposedFee, DateTime now)
    {
        if (Status != PostStatus.Open || ExpiresAt <= now) return MatchingErrors.PostNotOpen;
        if (tutorUserId == StudentUserId) return MatchingErrors.CannotApplyOwnPost;
        if (_applications.Any(a => a.TutorUserId == tutorUserId && a.Status is ApplicationStatus.Pending or ApplicationStatus.Accepted))
            return MatchingErrors.AlreadyApplied;

        var application = TutorApplication.Submit(tutorUserId, message, proposedFee, now);
        _applications.Add(application);
        return application;
    }

    public Result Withdraw(long tutorUserId, DateTime now)
    {
        var application = _applications.FirstOrDefault(a => a.TutorUserId == tutorUserId && a.Status == ApplicationStatus.Pending);
        if (application is null) return MatchingErrors.ApplicationNotFound;
        application.Close(ApplicationStatus.Withdrawn, now);
        return Result.Success();
    }

    // ----------------------- Học viên chọn gia sư (BR-02) -----------------------
    public Result Accept(long applicationId, long studentUserId, DateTime now)
    {
        if (!IsOwnedBy(studentUserId)) return MatchingErrors.NotPostOwner;
        if (Status != PostStatus.Open) return MatchingErrors.PostNotOpen;

        var chosen = _applications.FirstOrDefault(a => a.Id == applicationId);
        if (chosen is null || chosen.Status != ApplicationStatus.Pending) return MatchingErrors.ApplicationNotFound;

        chosen.Close(ApplicationStatus.Accepted, now);
        foreach (var other in _applications.Where(a => a.Status == ApplicationStatus.Pending))
            other.Close(ApplicationStatus.Rejected, now);

        Status = PostStatus.Matched;
        MatchedTutorUserId = chosen.TutorUserId;
        MatchedAt = now;
        Raise(new PostMatchedDomainEvent(this, chosen));
        return Result.Success();
    }

    public Result RejectApplication(long applicationId, long studentUserId, DateTime now)
    {
        if (!IsOwnedBy(studentUserId)) return MatchingErrors.NotPostOwner;
        var application = _applications.FirstOrDefault(a => a.Id == applicationId && a.Status == ApplicationStatus.Pending);
        if (application is null) return MatchingErrors.ApplicationNotFound;
        application.Close(ApplicationStatus.Rejected, now);
        return Result.Success();
    }

    public Result Close(long studentUserId, DateTime now)
    {
        if (!IsOwnedBy(studentUserId)) return MatchingErrors.NotPostOwner;
        if (Status is not (PostStatus.Open or PostStatus.PendingReview)) return MatchingErrors.PostNotOpen;

        Status = PostStatus.Closed;
        foreach (var pending in _applications.Where(a => a.Status == ApplicationStatus.Pending))
            pending.Close(ApplicationStatus.Rejected, now);
        return Result.Success();
    }

    /// <summary>BR-02: bài OPEN quá 14 ngày mà không có gia sư nào ứng tuyển → EXPIRED.</summary>
    public bool TryExpire(DateTime now)
    {
        if (Status != PostStatus.Open || ExpiresAt > now || _applications.Count > 0) return false;
        Status = PostStatus.Expired;
        return true;
    }

    /// <summary>
    /// FR-MATCH-04: lớp bị huỷ khi chưa học chính thức (gia sư/học viên rút lui sau học thử)
    /// → bài đăng mở lại để tìm gia sư khác.
    /// </summary>
    public Result Reopen(DateTime now)
    {
        if (Status != PostStatus.Matched) return MatchingErrors.PostNotMatched;

        var accepted = _applications.FirstOrDefault(a => a.Status == ApplicationStatus.Accepted);
        accepted?.Close(ApplicationStatus.Withdrawn, now);
        Status = PostStatus.Open;
        MatchedTutorUserId = null;
        MatchedAt = null;
        if (ExpiresAt < now.AddDays(7)) ExpiresAt = now.AddDays(7);
        return Result.Success();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Đơn ứng tuyển của gia sư vào bài đăng (bảng tutor_applications).</summary>
internal sealed class TutorApplication : Entity
{
    private TutorApplication()
    {
    }

    public long PostId { get; private set; }

    public long TutorUserId { get; private set; }

    public string? Message { get; private set; }

    public decimal? ProposedFee { get; private set; }

    public ApplicationStatus Status { get; private set; }

    public DateTime AppliedAt { get; private set; }

    public DateTime? RespondedAt { get; private set; }

    public static TutorApplication Submit(long tutorUserId, string? message, decimal? proposedFee, DateTime now) => new()
    {
        TutorUserId = tutorUserId,
        Message = string.IsNullOrWhiteSpace(message) ? null : message.Trim(),
        ProposedFee = proposedFee,
        Status = ApplicationStatus.Pending,
        AppliedAt = now,
    };

    public void Close(ApplicationStatus status, DateTime now)
    {
        Status = status;
        RespondedAt = now;
    }
}

/// <summary>Mang tham chiếu aggregate vì handler chạy sau SaveChanges (Id đã có).</summary>
internal sealed record PostMatchedDomainEvent(StudentPost Post, TutorApplication Application) : DomainEvent;
