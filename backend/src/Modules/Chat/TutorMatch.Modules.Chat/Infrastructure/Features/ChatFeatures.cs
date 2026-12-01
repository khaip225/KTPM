using FluentValidation;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Chat.Contracts;
using TutorMatch.Modules.Chat.Domain;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Moderation.Contracts;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Chat.Infrastructure.Features;

internal sealed record ChatMessageDto(
    long Id,
    long RoomId,
    long SenderUserId,
    string? Content,
    string? AttachmentUrl,
    string? AttachmentName,
    string? AttachmentType,
    bool IsMasked,
    DateTime CreatedAt);

internal sealed record ChatRoomDto(
    long Id,
    long OtherUserId,
    string OtherName,
    string? OtherAvatarUrl,
    string OtherRole,
    bool OtherOnline,
    DateTime? OtherLastReadAt,
    string? LastMessagePreview,
    DateTime? LastMessageAt,
    int UnreadCount,
    bool ContactSharingAllowed);

internal static class ChatErrors
{
    public static readonly Error RoomNotFound = Error.NotFound("Chat.RoomNotFound", "Không tìm thấy cuộc trò chuyện.");
    public static readonly Error UserNotFound = Error.NotFound("Chat.UserNotFound", "Không tìm thấy người dùng.");
    public static readonly Error SelfChat = Error.Validation("Chat.Self", "Không thể nhắn tin cho chính mình.");
    public static readonly Error NotAllowed = Error.Forbidden("Chat.NotAllowed", "Học viên chỉ nhắn tin với gia sư (và ngược lại).");
    public static readonly Error Empty = Error.Validation("Chat.Empty", "Tin nhắn không được để trống.");
    public static readonly Error BadFile = Error.Validation("Chat.BadFile", "Chỉ gửi ảnh (jpg/png/webp) hoặc PDF, tối đa 10MB.");
}

/// <summary>Logic dùng chung: kiểm tra quyền, BR-01, dựng DTO.</summary>
internal sealed class ChatService(
    ChatDbContext db, ICurrentUser currentUser, IProfilesModuleApi profiles, IClassroomModuleApi classroom, PresenceTracker presence)
{
    public long Me => currentUser.UserId!.Value;

    public async Task<ChatRoom?> GetMyRoomAsync(long roomId, CancellationToken ct)
    {
        var room = await db.Rooms.FirstOrDefaultAsync(r => r.Id == roomId, ct);
        return room is not null && room.Has(Me) ? room : null;
    }

    /// <summary>BR-01: chỉ được trao đổi SĐT/email/link khi gia sư – học viên đã có lớp ACTIVE với nhau.</summary>
    public async Task<bool> ContactSharingAllowedAsync(UserSummary a, UserSummary b, CancellationToken ct)
    {
        if (a.Role == Roles.Admin || b.Role == Roles.Admin) return true;
        var (tutor, student) = a.Role == Roles.Tutor ? (a, b) : (b, a);
        if (tutor.Role != Roles.Tutor || student.Role != Roles.Student) return false;
        return await classroom.HaveActiveClassAsync(tutor.Id, student.Id, ct);
    }

    public async Task<IReadOnlyList<ChatRoomDto>> ToDtosAsync(IReadOnlyList<ChatRoom> rooms, CancellationToken ct)
    {
        var me = Me;
        var users = await profiles.GetUsersAsync(rooms.Select(r => r.Other(me)).Append(me).Distinct().ToList(), ct);
        var roomIds = rooms.Select(r => r.Id).ToList();
        var lastReads = rooms.ToDictionary(r => r.Id, r => r.Members.First(m => m.UserId == me).LastReadAt ?? DateTime.MinValue);

        var unreadRaw = await db.Messages.AsNoTracking()
            .Where(m => roomIds.Contains(m.RoomId) && m.SenderUserId != me)
            .Select(m => new { m.RoomId, m.CreatedAt })
            .ToListAsync(ct);
        var unread = unreadRaw.Where(m => m.CreatedAt > lastReads[m.RoomId]).GroupBy(m => m.RoomId).ToDictionary(g => g.Key, g => g.Count());

        var result = new List<ChatRoomDto>();
        foreach (var room in rooms)
        {
            var otherId = room.Other(me);
            var other = users.GetValueOrDefault(otherId) ?? new UserSummary(otherId, $"Người dùng #{otherId}", null, Roles.Student);
            var mine = users.GetValueOrDefault(me) ?? new UserSummary(me, "", null, Roles.Student);
            result.Add(new ChatRoomDto(
                room.Id, otherId, other.FullName, other.AvatarUrl, other.Role, presence.IsOnline(otherId),
                room.Members.First(m => m.UserId == otherId).LastReadAt,
                room.LastMessagePreview, room.LastMessageAt, unread.GetValueOrDefault(room.Id),
                await ContactSharingAllowedAsync(mine, other, ct)));
        }

        return result;
    }

    public static ChatMessageDto ToDto(ChatMessage m) => new(
        m.Id, m.RoomId, m.SenderUserId, m.Content, m.AttachmentUrl, m.AttachmentName, m.AttachmentType, m.IsMasked, m.CreatedAt);
}

// ------------------------- Danh sách phòng -------------------------
internal sealed record GetMyRoomsQuery : IQuery<IReadOnlyList<ChatRoomDto>>;

internal sealed class GetMyRoomsHandler(ChatDbContext db, ChatService chat) : IQueryHandler<GetMyRoomsQuery, IReadOnlyList<ChatRoomDto>>
{
    public async Task<Result<IReadOnlyList<ChatRoomDto>>> Handle(GetMyRoomsQuery q, CancellationToken cancellationToken)
    {
        var me = chat.Me;
        var rooms = await db.Rooms.AsNoTracking().Where(r => r.UserAId == me || r.UserBId == me)
            .OrderByDescending(r => r.LastMessageAt ?? r.CreatedAt).Take(100).ToListAsync(cancellationToken);
        return Result.Success(await chat.ToDtosAsync(rooms, cancellationToken));
    }
}

// ------------------------- Mở (hoặc lấy) phòng với một người -------------------------
internal sealed record OpenRoomCommand(long UserId) : ICommand<ChatRoomDto>;

internal sealed class OpenRoomHandler(ChatDbContext db, ChatService chat, IProfilesModuleApi profiles, IDateTimeProvider clock)
    : ICommandHandler<OpenRoomCommand, ChatRoomDto>
{
    public async Task<Result<ChatRoomDto>> Handle(OpenRoomCommand c, CancellationToken cancellationToken)
    {
        var me = chat.Me;
        if (c.UserId == me) return ChatErrors.SelfChat;

        var users = await profiles.GetUsersAsync([me, c.UserId], cancellationToken);
        if (!users.TryGetValue(c.UserId, out var other) || !users.TryGetValue(me, out var mine)) return ChatErrors.UserNotFound;
        if (mine.Role != Roles.Admin && other.Role != Roles.Admin && mine.Role == other.Role) return ChatErrors.NotAllowed;

        var (a, b) = (Math.Min(me, c.UserId), Math.Max(me, c.UserId));
        var room = await db.Rooms.FirstOrDefaultAsync(r => r.UserAId == a && r.UserBId == b, cancellationToken);
        if (room is null)
        {
            room = ChatRoom.Between(me, c.UserId, clock.UtcNow);
            db.Rooms.Add(room);
            await db.SaveChangesAsync(cancellationToken);
        }

        return (await chat.ToDtosAsync([room], cancellationToken))[0];
    }
}

// ------------------------- Lịch sử tin nhắn -------------------------
internal sealed record GetMessagesQuery(long RoomId, long? BeforeId, int Take) : IQuery<IReadOnlyList<ChatMessageDto>>;

internal sealed class GetMessagesHandler(ChatDbContext db, ChatService chat) : IQueryHandler<GetMessagesQuery, IReadOnlyList<ChatMessageDto>>
{
    public async Task<Result<IReadOnlyList<ChatMessageDto>>> Handle(GetMessagesQuery q, CancellationToken cancellationToken)
    {
        if (await chat.GetMyRoomAsync(q.RoomId, cancellationToken) is null) return ChatErrors.RoomNotFound;

        var query = db.Messages.AsNoTracking().Where(m => m.RoomId == q.RoomId);
        if (q.BeforeId is { } before) query = query.Where(m => m.Id < before);

        var items = await query.OrderByDescending(m => m.Id).Take(Math.Clamp(q.Take, 1, 100)).ToListAsync(cancellationToken);
        IReadOnlyList<ChatMessageDto> result = items.OrderBy(m => m.Id).Select(ChatService.ToDto).ToList();
        return Result.Success(result);
    }
}

// ------------------------- Gửi tin (văn bản / tệp) -------------------------
internal sealed record SendMessageCommand(long RoomId, string? Content, FileUpload? File) : ICommand<ChatMessageDto>;

internal sealed class SendMessageValidator : AbstractValidator<SendMessageCommand>
{
    public SendMessageValidator() => RuleFor(c => c.Content).MaximumLength(2000).WithMessage("Tin nhắn tối đa 2000 ký tự.");
}

internal sealed class SendMessageHandler(
    ChatDbContext db,
    ChatService chat,
    IProfilesModuleApi profiles,
    IModerationModuleApi moderation,
    IFileStorage storage,
    IHubContext<ChatHub> hub,
    PresenceTracker presence,
    IEventBus eventBus,
    IDateTimeProvider clock) : ICommandHandler<SendMessageCommand, ChatMessageDto>
{
    public async Task<Result<ChatMessageDto>> Handle(SendMessageCommand c, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(c.Content) && c.File is null) return ChatErrors.Empty;

        var room = await chat.GetMyRoomAsync(c.RoomId, cancellationToken);
        if (room is null) return ChatErrors.RoomNotFound;

        var me = chat.Me;
        var recipient = room.Other(me);

        ChatAttachment? attachment = null;
        if (c.File is { } file)
        {
            if (!FileRules.DocumentContentTypes.Contains(file.ContentType) || file.Length > FileRules.MaxDocumentBytes) return ChatErrors.BadFile;
            var stored = await storage.SaveAsync(file, $"chat/{room.Id}", cancellationToken);
            attachment = new ChatAttachment(stored.Url, stored.FileName, stored.ContentType);
        }

        var message = room.Post(me, c.Content, attachment, clock.UtcNow);

        // BR-01: chưa có lớp ACTIVE → che SĐT / email / link MXH trước khi lưu.
        if (message.Content is { } text)
        {
            var screening = moderation.Screen(text);
            if (screening.Matches.Count > 0)
            {
                var users = await profiles.GetUsersAsync([me, recipient], cancellationToken);
                if (users.TryGetValue(me, out var a) && users.TryGetValue(recipient, out var b)
                    && !await chat.ContactSharingAllowedAsync(a, b, cancellationToken))
                {
                    var contactMatches = screening.Matches;
                    message.Mask(moderation.Mask(text, contactMatches));
                }
            }
        }

        db.Messages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        var dto = ChatService.ToDto(message);
        await hub.Clients.Users(me.ToString(), recipient.ToString()).SendAsync("message", dto, cancellationToken);
        await eventBus.PublishAsync(
            new MessageSentIntegrationEvent(room.Id, message.Id, me, recipient, message.Preview, presence.IsOnline(recipient)), cancellationToken);
        return dto;
    }
}

// ------------------------- Đánh dấu đã xem -------------------------
internal sealed record MarkRoomReadCommand(long RoomId) : ICommand;

internal sealed class MarkRoomReadHandler(ChatDbContext db, ChatService chat, IHubContext<ChatHub> hub, IDateTimeProvider clock)
    : ICommandHandler<MarkRoomReadCommand>
{
    public async Task<Result> Handle(MarkRoomReadCommand c, CancellationToken cancellationToken)
    {
        var room = await chat.GetMyRoomAsync(c.RoomId, cancellationToken);
        if (room is null) return ChatErrors.RoomNotFound;

        var now = clock.UtcNow;
        room.MarkRead(chat.Me, now);
        await db.SaveChangesAsync(cancellationToken);
        await hub.Clients.User(room.Other(chat.Me).ToString()).SendAsync("read", new { roomId = room.Id, userId = chat.Me, at = now }, cancellationToken);
        return Result.Success();
    }
}
