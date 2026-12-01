using TutorMatch.Application.Abstractions.Events;

namespace TutorMatch.Modules.Moderation.Contracts;

/// <summary>Service contract của module Moderation (FR-MOD, BR-01).</summary>
public interface IModerationModuleApi
{
    /// <summary>Quét nội dung: SĐT, email, link mạng xã hội, từ ngữ vi phạm.</summary>
    ScreeningResult Screen(string? text);

    /// <summary>Thay các đoạn vi phạm (SĐT, email, link) bằng "***" — dùng cho chat & bio (BR-01).</summary>
    string Mask(string text, IReadOnlyList<string> matches);

    /// <summary>FR-MOD-02: phân tích sắc thái đánh giá, phát hiện mâu thuẫn giữa số sao và nội dung.</summary>
    Task<SentimentResult> AnalyzeReviewAsync(string? content, int stars, CancellationToken cancellationToken = default);
}

public sealed record ScreeningResult(bool IsFlagged, IReadOnlyList<string> Reasons, IReadOnlyList<string> Matches)
{
    public static ScreeningResult Clean { get; } = new(false, [], []);
}

/// <param name="Score">-1 (rất tiêu cực) → 1 (rất tích cực).</param>
/// <param name="IsSuspicious">Mâu thuẫn số sao / nội dung hoặc dấu hiệu spam → cần duyệt tay.</param>
public sealed record SentimentResult(decimal Score, bool IsSuspicious, string? Reason, string Engine);

public static class ModerationTargets
{
    public const string Post = "Post";
    public const string Review = "Review";
    public const string Bio = "Bio";
}

/// <summary>Module khác báo nội dung bị giữ lại → vào hàng đợi duyệt tay (FR-MOD-03/04).</summary>
public sealed record ContentFlaggedIntegrationEvent(
    string TargetType, long TargetId, long AuthorUserId, string Content, IReadOnlyList<string> Reasons, IReadOnlyList<string> Matches)
    : IntegrationEvent;

/// <summary>Admin quyết định trên hàng đợi → module sở hữu nội dung áp dụng (hiện/ẩn bài, review...).</summary>
public sealed record ModerationDecidedIntegrationEvent(string TargetType, long TargetId, long AuthorUserId, bool Approved, string? Note)
    : IntegrationEvent;
