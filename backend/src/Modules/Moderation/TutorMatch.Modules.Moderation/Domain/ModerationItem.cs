using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Moderation.Domain;

internal enum ModerationStatus
{
    Pending,
    Approved,
    Rejected,
}

/// <summary>
/// Một nội dung bị bộ lọc giữ lại chờ admin duyệt tay (bảng moderation_items — FR-MOD-03/04).
/// Nội dung gốc thuộc module khác; ở đây chỉ lưu bản chụp + lý do.
/// </summary>
internal sealed class ModerationItem : AggregateRoot
{
    private ModerationItem()
    {
    }

    public string TargetType { get; private set; } = string.Empty;

    public long TargetId { get; private set; }

    public long AuthorUserId { get; private set; }

    public string ContentSnapshot { get; private set; } = string.Empty;

    /// <summary>Các lý do, phân tách bằng "|".</summary>
    public string Reasons { get; private set; } = string.Empty;

    /// <summary>Đoạn văn bản vi phạm để tô sáng, phân tách bằng "|".</summary>
    public string Matches { get; private set; } = string.Empty;

    public ModerationStatus Status { get; private set; }

    public long? ReviewedByUserId { get; private set; }

    public DateTime? ReviewedAt { get; private set; }

    public string? Note { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static ModerationItem Flag(
        string targetType, long targetId, long authorUserId, string content, IEnumerable<string> reasons, IEnumerable<string> matches, DateTime now) =>
        new()
        {
            TargetType = targetType,
            TargetId = targetId,
            AuthorUserId = authorUserId,
            ContentSnapshot = content.Length > 4000 ? content[..4000] : content,
            Reasons = string.Join("|", reasons),
            Matches = string.Join("|", matches),
            Status = ModerationStatus.Pending,
            CreatedAt = now,
        };

    public void Refresh(string content, IEnumerable<string> reasons, IEnumerable<string> matches, DateTime now)
    {
        ContentSnapshot = content.Length > 4000 ? content[..4000] : content;
        Reasons = string.Join("|", reasons);
        Matches = string.Join("|", matches);
        CreatedAt = now;
    }

    public Result Decide(bool approve, long adminUserId, string? note, DateTime now)
    {
        if (Status != ModerationStatus.Pending)
            return Error.Conflict("Moderation.AlreadyDecided", "Nội dung này đã được xử lý.");

        Status = approve ? ModerationStatus.Approved : ModerationStatus.Rejected;
        ReviewedByUserId = adminUserId;
        ReviewedAt = now;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        return Result.Success();
    }

    /// <summary>Đã được xử lý ở nơi khác (vd. admin duyệt ngay ở màn Bài đăng).</summary>
    public void ResolveExternally(bool approved, DateTime now)
    {
        if (Status != ModerationStatus.Pending) return;
        Status = approved ? ModerationStatus.Approved : ModerationStatus.Rejected;
        ReviewedAt = now;
        Note = "Đã xử lý tại màn quản lý nội dung gốc";
    }
}
