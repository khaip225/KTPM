using TutorMatch.SharedKernel.Events;
using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Profiles.Domain;

internal enum TeachingMode
{
    Online,
    Offline,
    Both,
}

internal enum KycStatus
{
    None,
    Pending,
    Approved,
    Rejected,
}

/// <summary>Hồ sơ giảng dạy của gia sư (bảng tutor_profiles — FR-PROFILE-02, FR-KYC).</summary>
internal sealed class TutorProfile : AggregateRoot, IAuditable
{
    public const decimal MaxTeachingFee = 10_000_000m;

    private readonly List<ProfileSubject> _subjects = [];

    private TutorProfile()
    {
    }

    public long UserId { get; private set; }

    public int ExperienceYears { get; private set; }

    /// <summary>Học phí đề xuất (VNĐ / buổi).</summary>
    public decimal TeachingFee { get; private set; }

    public decimal RatingAvg { get; private set; }

    public int TotalReviews { get; private set; }

    public decimal ResponseRate { get; private set; }

    public bool TrustedBadge { get; private set; }

    public string? EducationLevel { get; private set; }

    public string? University { get; private set; }

    public string? Major { get; private set; }

    public TeachingMode TeachingMode { get; private set; } = TeachingMode.Both;

    public bool IsKycVerified { get; private set; }

    public KycStatus KycStatus { get; private set; } = KycStatus.None;

    public string? KycRejectReason { get; private set; }

    public DateTime? KycSubmittedAt { get; private set; }

    public DateTime? KycReviewedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    /// <summary>FR-SUBJECT-02: một gia sư dạy nhiều môn (bảng tutor_subjects).</summary>
    public IReadOnlyCollection<ProfileSubject> Subjects => _subjects.AsReadOnly();

    public static TutorProfile CreateFor(long userId) => new() { UserId = userId };

    public void UpdateTeachingProfile(
        int experienceYears, decimal teachingFee, string? educationLevel, string? university, string? major, TeachingMode mode)
    {
        ExperienceYears = experienceYears;
        TeachingFee = teachingFee;
        EducationLevel = Clean(educationLevel);
        University = Clean(university);
        Major = Clean(major);
        TeachingMode = mode;
    }

    public void SetSubjects(IEnumerable<long> subjectIds, DateTime now) => ProfileSubject.Sync(_subjects, subjectIds, now);

    /// <summary>Cập nhật điểm đánh giá tổng hợp (module Reviews tính, FR-RATE-03).</summary>
    public void UpdateRatingStats(decimal ratingAvg, int totalReviews, decimal? responseRate = null)
    {
        RatingAvg = Math.Round(Math.Clamp(ratingAvg, 0, 5), 2);
        TotalReviews = Math.Max(0, totalReviews);
        if (responseRate is { } rate) ResponseRate = Math.Clamp(rate, 0, 100);
    }

    /// <summary>Gia sư nộp tài liệu KYC → chờ duyệt.</summary>
    public Result MarkKycSubmitted(DateTime now)
    {
        if (KycStatus == KycStatus.Approved) return ProfileErrors.KycAlreadyApproved;

        KycStatus = KycStatus.Pending;
        KycRejectReason = null;
        KycSubmittedAt = now;
        return Result.Success();
    }

    /// <summary>FR-KYC-02/03: duyệt hồ sơ → tích xanh (Trusted Badge), mở khoá nhận lớp.</summary>
    public Result ApproveKyc(DateTime now)
    {
        if (KycStatus != KycStatus.Pending) return ProfileErrors.KycNotPending;

        KycStatus = KycStatus.Approved;
        IsKycVerified = true;
        TrustedBadge = true;
        KycReviewedAt = now;
        Raise(new TutorKycReviewedDomainEvent(UserId, Approved: true, Reason: null));
        return Result.Success();
    }

    public Result RejectKyc(string reason, DateTime now)
    {
        if (KycStatus != KycStatus.Pending) return ProfileErrors.KycNotPending;

        KycStatus = KycStatus.Rejected;
        IsKycVerified = false;
        TrustedBadge = false;
        KycRejectReason = reason.Trim();
        KycReviewedAt = now;
        Raise(new TutorKycReviewedDomainEvent(UserId, Approved: false, Reason: KycRejectReason));
        return Result.Success();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Hồ sơ học tập của học viên (bảng student_profiles — FR-PROFILE-03).</summary>
internal sealed class StudentProfile : AggregateRoot, IAuditable
{
    private readonly List<ProfileSubject> _subjects = [];

    private StudentProfile()
    {
    }

    public long UserId { get; private set; }

    /// <summary>Khối lớp hiện tại (vd. "Lớp 12").</summary>
    public string Grade { get; private set; } = string.Empty;

    public string? ParentName { get; private set; }

    public string? ParentPhone { get; private set; }

    public string? LearningGoal { get; private set; }

    public decimal? BudgetMin { get; private set; }

    public decimal? BudgetMax { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    /// <summary>Các môn cần hỗ trợ (bảng student_subjects).</summary>
    public IReadOnlyCollection<ProfileSubject> Subjects => _subjects.AsReadOnly();

    public static StudentProfile CreateFor(long userId) => new() { UserId = userId };

    public void UpdateLearningProfile(
        string? grade, string? parentName, string? parentPhone, string? learningGoal, decimal? budgetMin, decimal? budgetMax)
    {
        Grade = grade?.Trim() ?? string.Empty;
        ParentName = Clean(parentName);
        ParentPhone = Clean(parentPhone);
        LearningGoal = Clean(learningGoal);
        BudgetMin = budgetMin;
        BudgetMax = budgetMax;
    }

    public void SetSubjects(IEnumerable<long> subjectIds, DateTime now) => ProfileSubject.Sync(_subjects, subjectIds, now);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

internal sealed class AdminProfile : AggregateRoot
{
    private AdminProfile()
    {
    }

    public long UserId { get; private set; }

    public string? Department { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static AdminProfile CreateFor(long userId, DateTime now) =>
        new() { UserId = userId, Department = "Vận hành", CreatedAt = now };
}

/// <summary>Liên kết hồ sơ ↔ môn học (chỉ lưu SubjectId — môn học thuộc module Catalog).</summary>
internal sealed class ProfileSubject
{
    private ProfileSubject()
    {
    }

    public long SubjectId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>Đồng bộ danh sách: giữ môn cũ còn chọn, xoá môn bỏ chọn, thêm môn mới (tránh xoá-thêm lại cùng khoá).</summary>
    public static void Sync(List<ProfileSubject> current, IEnumerable<long> subjectIds, DateTime now)
    {
        var wanted = subjectIds.Distinct().ToHashSet();
        current.RemoveAll(s => !wanted.Contains(s.SubjectId));
        foreach (var id in wanted.Where(id => current.All(s => s.SubjectId != id)))
            current.Add(new ProfileSubject { SubjectId = id, CreatedAt = now });
    }
}

internal sealed record TutorKycReviewedDomainEvent(long TutorUserId, bool Approved, string? Reason) : DomainEvent;
