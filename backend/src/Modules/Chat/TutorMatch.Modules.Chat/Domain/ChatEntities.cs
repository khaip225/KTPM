using TutorMatch.SharedKernel.Primitives;

namespace TutorMatch.Modules.Chat.Domain;

/// <summary>Phòng chat 1-1 giữa hai người dùng (bảng chat_rooms). Cặp (UserA &lt; UserB) là duy nhất.</summary>
internal sealed class ChatRoom : AggregateRoot
{
    private readonly List<ChatMember> _members = [];

    private ChatRoom()
    {
    }

    public long UserAId { get; private set; }

    public long UserBId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? LastMessageAt { get; private set; }

    public string? LastMessagePreview { get; private set; }

    public IReadOnlyCollection<ChatMember> Members => _members;

    public static ChatRoom Between(long userId1, long userId2, DateTime now)
    {
        var room = new ChatRoom { UserAId = Math.Min(userId1, userId2), UserBId = Math.Max(userId1, userId2), CreatedAt = now };
        room._members.Add(new ChatMember(room.UserAId));
        room._members.Add(new ChatMember(room.UserBId));
        return room;
    }

    public bool Has(long userId) => UserAId == userId || UserBId == userId;

    public long Other(long userId) => UserAId == userId ? UserBId : UserAId;

    public ChatMessage Post(long senderId, string? content, ChatAttachment? attachment, DateTime now)
    {
        var message = ChatMessage.Create(Id, senderId, content, attachment, now);
        LastMessageAt = now;
        LastMessagePreview = message.Preview;
        MarkRead(senderId, now);
        return message;
    }

    /// <summary>FR-CHAT-03: trạng thái "đã xem" — lưu thời điểm đọc cuối cùng của từng thành viên.</summary>
    public void MarkRead(long userId, DateTime now) => _members.First(m => m.UserId == userId).LastReadAt = now;
}

internal sealed class ChatMember : Entity
{
    private ChatMember()
    {
    }

    public ChatMember(long userId) => UserId = userId;

    public long RoomId { get; private set; }

    public long UserId { get; private set; }

    public DateTime? LastReadAt { get; set; }
}

internal sealed record ChatAttachment(string Url, string FileName, string ContentType);

/// <summary>Tin nhắn (bảng chat_messages) — văn bản và/hoặc tệp đính kèm (FR-CHAT-02).</summary>
internal sealed class ChatMessage : Entity
{
    private ChatMessage()
    {
    }

    public long RoomId { get; private set; }

    public long SenderUserId { get; private set; }

    public string? Content { get; private set; }

    public string? AttachmentUrl { get; private set; }

    public string? AttachmentName { get; private set; }

    public string? AttachmentType { get; private set; }

    /// <summary>Nội dung đã bị che SĐT/email/link do hai bên chưa có lớp học (BR-01).</summary>
    public bool IsMasked { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public string Preview => Content is { Length: > 0 } c
        ? (c.Length > 80 ? c[..80] + "…" : c)
        : AttachmentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true ? "[Hình ảnh]" : "[Tệp đính kèm]";

    public static ChatMessage Create(long roomId, long senderId, string? content, ChatAttachment? attachment, DateTime now) => new()
    {
        RoomId = roomId,
        SenderUserId = senderId,
        Content = string.IsNullOrWhiteSpace(content) ? null : content.Trim(),
        AttachmentUrl = attachment?.Url,
        AttachmentName = attachment?.FileName,
        AttachmentType = attachment?.ContentType,
        CreatedAt = now,
    };

    public void Mask(string masked)
    {
        Content = masked;
        IsMasked = true;
    }
}
