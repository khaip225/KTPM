using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Reviews.Domain;

internal enum ReviewStatus
{
    Published,
    PendingReview,
    Hidden,
}

internal enum ReportStatus
{
    Open,
    Resolved,
    Dismissed,
}

internal static class ReviewErrors
{
    public static readonly Error NotFound = Error.NotFound("Review.NotFound", "Không tìm thấy đánh giá.");
    public static readonly Error NotEligible = Error.Forbidden("Review.NotEligible", "Bạn chỉ có thể đánh giá gia sư đã/đang dạy bạn (lớp chính thức).");
    public static readonly Error AlreadyReviewed = Error.Conflict("Review.AlreadyReviewed", "Bạn đã đánh giá lớp học này rồi.");
    public static readonly Error ReportNotFound = Error.NotFound("Review.ReportNotFound", "Không tìm thấy báo cáo.");
    public static readonly Error AlreadyReported = Error.Conflict("Review.AlreadyReported", "Bạn đã báo cáo đánh giá này.");
    public static readonly Error NotYourReview = Error.Forbidden("Review.NotYours", "Bạn chỉ phản hồi đánh giá về chính mình.");
}

/// <summary>
/// Đánh giá gia sư theo 4 tiêu chí (FR-RATE-01): chuyên môn, phương pháp, thái độ, đúng giờ.
/// Điểm tổng = trung bình 4 tiêu chí. Có thể ẩn danh (FR-RATE-02).
/// </summary>
internal sealed class Review : AggregateRoot
{
    private Review()
    {
    }

    public long TutorUserId { get; private set; }

    public long StudentUserId { get; private set; }

    public long ClassId { get; private set; }

    public int Expertise { get; private set; }

    public int Method { get; private set; }

    public int Attitude { get; private set; }

    public int Punctuality { get; private set; }

    public decimal Rating { get; private set; }

    public string? Content { get; private set; }

    public bool IsAnonymous { get; private set; }

    public ReviewStatus Status { get; private set; }

    /// <summary>Điểm sắc thái -1..1 (FR-MOD-02).</summary>
    public decimal? SentimentScore { get; private set; }

    public string? SentimentEngine { get; private set; }

    public string? FlagReason { get; private set; }

    public string? TutorReply { get; private set; }

    public DateTime? TutorRepliedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static Review Write(
        long tutorId, long studentId, long classId, int expertise, int method, int attitude, int punctuality,
        string? content, bool anonymous, DateTime now) => new()
        {
            TutorUserId = tutorId,
            StudentUserId = studentId,
            ClassId = classId,
            Expertise = expertise,
            Method = method,
            Attitude = attitude,
            Punctuality = punctuality,
            Rating = Math.Round((expertise + method + attitude + punctuality) / 4m, 2),
            Content = string.IsNullOrWhiteSpace(content) ? null : content.Trim(),
            IsAnonymous = anonymous,
            Status = ReviewStatus.Published,
            CreatedAt = now,
        };

    public void ApplySentiment(decimal score, string engine) => (SentimentScore, SentimentEngine) = (score, engine);

    /// <summary>Bị bộ lọc giữ lại → chờ admin duyệt (FR-MOD-03).</summary>
    public void HoldForReview(string reason)
    {
        Status = ReviewStatus.PendingReview;
        FlagReason = reason.Length > 300 ? reason[..300] : reason;
    }

    public void Publish() => Status = ReviewStatus.Published;

    public void Hide(string? reason)
    {
        Status = ReviewStatus.Hidden;
        if (!string.IsNullOrWhiteSpace(reason)) FlagReason = reason.Length > 300 ? reason[..300] : reason;
    }

    public void Reply(string reply, DateTime now)
    {
        TutorReply = reply.Trim();
        TutorRepliedAt = now;
    }
}

/// <summary>Báo cáo đánh giá sai sự thật / xúc phạm (bảng review_reports — FR-RATE-05).</summary>
internal sealed class ReviewReport : AggregateRoot
{
    private ReviewReport()
    {
    }

    public long ReviewId { get; private set; }

    public long ReporterUserId { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public ReportStatus Status { get; private set; }

    public long? ResolvedByUserId { get; private set; }

    public DateTime? ResolvedAt { get; private set; }

    public string? ResolutionNote { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static ReviewReport File(long reviewId, long reporterId, string reason, DateTime now) =>
        new() { ReviewId = reviewId, ReporterUserId = reporterId, Reason = reason.Trim(), Status = ReportStatus.Open, CreatedAt = now };

    public void Resolve(bool upheld, long adminId, string? note, DateTime now)
    {
        Status = upheld ? ReportStatus.Resolved : ReportStatus.Dismissed;
        ResolvedByUserId = adminId;
        ResolvedAt = now;
        ResolutionNote = note;
    }
}
