using TutorMatch.SharedKernel.Events;
using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Matching.Domain;

internal enum ClassRequestStatus
{
    Pending,
    Accepted,
    Rejected,
    Cancelled,
}

/// <summary>
/// Học viên đặt lịch trực tiếp với một gia sư (nút "Đặt lịch" / "Học thử" trên hồ sơ gia sư).
/// Gia sư phản hồi Chấp nhận / Từ chối (FR-MATCH-03).
/// </summary>
internal sealed class ClassRequest : AggregateRoot, IAuditable
{
    private ClassRequest()
    {
    }

    public long StudentUserId { get; private set; }

    public long TutorUserId { get; private set; }

    public long SubjectId { get; private set; }

    public string? Message { get; private set; }

    /// <summary>Thời gian mong muốn, vd. "Tối thứ 3, 5 từ 19h".</summary>
    public string? ProposedSchedule { get; private set; }

    public TeachingMode TeachingMode { get; private set; }

    public string? Address { get; private set; }

    public decimal ProposedFee { get; private set; }

    public bool IsTrial { get; private set; }

    public ClassRequestStatus Status { get; private set; }

    public string? RejectReason { get; private set; }

    public DateTime? RespondedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public static Result<ClassRequest> Create(
        long studentUserId, long tutorUserId, long subjectId, string? message, string? proposedSchedule,
        TeachingMode mode, string? address, decimal proposedFee, bool isTrial)
    {
        if (studentUserId == tutorUserId) return MatchingErrors.CannotRequestSelf;
        if (mode == TeachingMode.Offline && string.IsNullOrWhiteSpace(address)) return MatchingErrors.AddressRequired;

        return new ClassRequest
        {
            StudentUserId = studentUserId,
            TutorUserId = tutorUserId,
            SubjectId = subjectId,
            Message = Clean(message),
            ProposedSchedule = Clean(proposedSchedule),
            TeachingMode = mode,
            Address = Clean(address),
            ProposedFee = proposedFee,
            IsTrial = isTrial,
            Status = ClassRequestStatus.Pending,
        };
    }

    public Result Accept(long tutorUserId, DateTime now)
    {
        if (tutorUserId != TutorUserId) return MatchingErrors.RequestNotFound;
        if (Status != ClassRequestStatus.Pending) return MatchingErrors.RequestNotPending;

        Status = ClassRequestStatus.Accepted;
        RespondedAt = now;
        Raise(new ClassRequestAcceptedDomainEvent(this));
        return Result.Success();
    }

    public Result Reject(long tutorUserId, string? reason, DateTime now)
    {
        if (tutorUserId != TutorUserId) return MatchingErrors.RequestNotFound;
        if (Status != ClassRequestStatus.Pending) return MatchingErrors.RequestNotPending;

        Status = ClassRequestStatus.Rejected;
        RejectReason = Clean(reason);
        RespondedAt = now;
        return Result.Success();
    }

    public Result Cancel(long studentUserId, DateTime now)
    {
        if (studentUserId != StudentUserId) return MatchingErrors.RequestNotFound;
        if (Status != ClassRequestStatus.Pending) return MatchingErrors.RequestNotPending;

        Status = ClassRequestStatus.Cancelled;
        RespondedAt = now;
        return Result.Success();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

internal sealed record ClassRequestAcceptedDomainEvent(ClassRequest Request) : DomainEvent;

/// <summary>Lưu lại điểm xếp hạng mỗi lần gợi ý gia sư cho bài đăng (bảng ai_matching_logs).</summary>
internal sealed class MatchingLog : AggregateRoot
{
    private MatchingLog()
    {
    }

    public long PostId { get; private set; }

    public long StudentUserId { get; private set; }

    public long TutorUserId { get; private set; }

    public decimal MatchingScore { get; private set; }

    public decimal DistanceScore { get; private set; }

    public decimal FeeScore { get; private set; }

    public decimal RatingScore { get; private set; }

    public decimal ResponseScore { get; private set; }

    public decimal ExperienceScore { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static MatchingLog Record(
        long postId, long studentUserId, long tutorUserId, decimal total, IReadOnlyDictionary<string, decimal> breakdown, DateTime now) =>
        new()
        {
            PostId = postId,
            StudentUserId = studentUserId,
            TutorUserId = tutorUserId,
            MatchingScore = total,
            DistanceScore = breakdown.GetValueOrDefault("distance"),
            FeeScore = breakdown.GetValueOrDefault("fee"),
            RatingScore = breakdown.GetValueOrDefault("rating"),
            ResponseScore = breakdown.GetValueOrDefault("response"),
            ExperienceScore = breakdown.GetValueOrDefault("experience"),
            CreatedAt = now,
        };
}

internal static class MatchingErrors
{
    public static readonly Error PostNotFound = Error.NotFound("Post.NotFound", "Không tìm thấy bài đăng.");
    public static readonly Error PostNotOpen = Error.Conflict("Post.NotOpen", "Bài đăng không còn mở nhận gia sư.");
    public static readonly Error PostNotMatched = Error.Conflict("Post.NotMatched", "Bài đăng chưa ở trạng thái đã ghép.");
    public static readonly Error PostNotPendingReview = Error.Conflict("Post.NotPendingReview", "Bài đăng không ở trạng thái chờ duyệt.");
    public static readonly Error NotPostOwner = Error.Forbidden("Post.NotOwner", "Bạn không phải người đăng bài này.");
    public static readonly Error CannotApplyOwnPost = Error.Conflict("Post.ApplyOwn", "Không thể ứng tuyển vào bài của chính mình.");
    public static readonly Error AlreadyApplied = Error.Conflict("Post.AlreadyApplied", "Bạn đã ứng tuyển bài đăng này rồi.");
    public static readonly Error ApplicationNotFound = Error.NotFound("Application.NotFound", "Không tìm thấy đơn ứng tuyển đang chờ.");
    public static readonly Error KycRequired = Error.Forbidden("Tutor.KycRequired",
        "Bạn cần hoàn tất xác thực danh tính (KYC) trước khi nhận lớp.");
    public static readonly Error TutorNotFound = Error.NotFound("Tutor.NotFound", "Không tìm thấy gia sư.");
    public static readonly Error SubjectNotTaught = Error.Validation("Tutor.SubjectNotTaught", "Gia sư không dạy môn học này.");
    public static readonly Error SubjectInvalid = Error.Validation("Subject.Invalid", "Môn học không tồn tại hoặc đã ngừng.");
    public static readonly Error RequestNotFound = Error.NotFound("ClassRequest.NotFound", "Không tìm thấy yêu cầu đặt lịch.");
    public static readonly Error RequestNotPending = Error.Conflict("ClassRequest.NotPending", "Yêu cầu đã được xử lý.");
    public static readonly Error RequestDuplicate = Error.Conflict("ClassRequest.Duplicate", "Bạn đã gửi yêu cầu tới gia sư này và đang chờ phản hồi.");
    public static readonly Error CannotRequestSelf = Error.Conflict("ClassRequest.Self", "Không thể đặt lịch với chính mình.");
    public static readonly Error AddressRequired = Error.Validation("ClassRequest.AddressRequired", "Học tại nhà cần nhập địa chỉ.");
}
