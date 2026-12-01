namespace TutorMatch.Modules.Notification.Contracts;

/// <summary>
/// Service contract của module Notification (FR-NOTI). Đa số thông báo được tạo tự động khi Notification
/// lắng nghe integration event của module khác; contract này cho trường hợp module muốn gửi trực tiếp.
/// </summary>
public interface INotificationModuleApi
{
    Task NotifyAsync(NotificationRequest request, CancellationToken cancellationToken = default);
}

public sealed record NotificationRequest(
    IReadOnlyCollection<long> RecipientUserIds, string Title, string Content, string Type, string? Link = null, long? SenderUserId = null);

/// <summary>Loại thông báo (SRS: SYSTEM, PAYMENT, SCHEDULE, CLASS, CHAT + bổ sung).</summary>
public static class NotificationTypes
{
    public const string System = "System";
    public const string Payment = "Payment";
    public const string Schedule = "Schedule";
    public const string Class = "Class";
    public const string Chat = "Chat";
    public const string Review = "Review";
    public const string Kyc = "Kyc";
    public const string Ticket = "Ticket";
    public const string Commission = "Commission";
}
