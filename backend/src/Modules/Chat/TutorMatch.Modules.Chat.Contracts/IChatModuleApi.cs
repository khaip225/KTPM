using TutorMatch.Application.Abstractions.Events;

namespace TutorMatch.Modules.Chat.Contracts;

/// <summary>Service contract của module Chat (FR-CHAT).</summary>
public interface IChatModuleApi
{
    /// <summary>Người dùng có đang kết nối realtime không (FR-CHAT-03: online status).</summary>
    bool IsOnline(long userId);
}

/// <summary>Có tin nhắn mới. Notification chỉ tạo thông báo khi người nhận đang offline.</summary>
public sealed record MessageSentIntegrationEvent(
    long RoomId, long MessageId, long SenderUserId, long RecipientUserId, string Preview, bool RecipientOnline) : IntegrationEvent;
