using TutorMatch.SharedKernel.Primitives;

namespace TutorMatch.Modules.Notification.Domain;

/// <summary>Một thông báo gửi tới một người dùng (bảng notifications — FR-NOTI).</summary>
internal sealed class UserNotification : AggregateRoot
{
    private UserNotification()
    {
    }

    public long ReceiverUserId { get; private set; }

    public long? SenderUserId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Content { get; private set; } = string.Empty;

    /// <summary>System | Payment | Schedule | Class | Chat | Review | Kyc | Ticket | Commission.</summary>
    public string Type { get; private set; } = string.Empty;

    /// <summary>Trang FE nên mở khi bấm vào thông báo (vd. "classes", "tuition").</summary>
    public string? Link { get; private set; }

    public bool IsRead { get; private set; }

    public DateTime? ReadAt { get; private set; }

    public long? CampaignId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static UserNotification Create(
        long receiverUserId, string title, string content, string type, string? link, long? senderUserId, long? campaignId, DateTime now) => new()
        {
            ReceiverUserId = receiverUserId,
            Title = title.Length > 255 ? title[..255] : title,
            Content = content.Length > 2000 ? content[..2000] : content,
            Type = type,
            Link = link,
            SenderUserId = senderUserId,
            CampaignId = campaignId,
            CreatedAt = now,
        };

    public void MarkRead(DateTime now)
    {
        if (IsRead) return;
        IsRead = true;
        ReadAt = now;
    }
}

internal enum CampaignAudience
{
    All,
    Tutors,
    Students,
    Class,
}

/// <summary>
/// Một đợt thông báo hàng loạt (FR-NOTI-02: admin gửi toàn hệ thống / chỉ gia sư / chỉ học viên;
/// FR-NOTI-03: gia sư gửi cho học sinh của lớp mình).
/// </summary>
internal sealed class NotificationCampaign : AggregateRoot
{
    private NotificationCampaign()
    {
    }

    public long SenderUserId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Content { get; private set; } = string.Empty;

    public CampaignAudience Audience { get; private set; }

    public long? ClassId { get; private set; }

    public int TotalRecipients { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static NotificationCampaign Start(long senderUserId, string title, string content, CampaignAudience audience, long? classId, DateTime now) =>
        new() { SenderUserId = senderUserId, Title = title, Content = content, Audience = audience, ClassId = classId, CreatedAt = now };

    public void SetRecipients(int count) => TotalRecipients = count;
}
