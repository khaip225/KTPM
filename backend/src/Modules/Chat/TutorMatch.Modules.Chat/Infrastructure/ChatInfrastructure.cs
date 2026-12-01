using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Chat.Contracts;
using TutorMatch.Modules.Chat.Domain;

namespace TutorMatch.Modules.Chat.Infrastructure;

internal sealed class ChatDbContext(DbContextOptions<ChatDbContext> options) : ModuleDbContext(options)
{
    protected override string Schema => ChatModule.SchemaName;

    public DbSet<ChatRoom> Rooms => Set<ChatRoom>();

    public DbSet<ChatMessage> Messages => Set<ChatMessage>();
}

internal sealed class ChatRoomConfiguration : IEntityTypeConfiguration<ChatRoom>
{
    public void Configure(EntityTypeBuilder<ChatRoom> builder)
    {
        builder.ToTable("chat_rooms");
        builder.HasIndex(r => new { r.UserAId, r.UserBId }).IsUnique();
        builder.Property(r => r.LastMessagePreview).HasMaxLength(120);
        builder.HasMany(r => r.Members).WithOne().HasForeignKey(m => m.RoomId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Members).AutoInclude();
    }
}

internal sealed class ChatMemberConfiguration : IEntityTypeConfiguration<ChatMember>
{
    public void Configure(EntityTypeBuilder<ChatMember> builder)
    {
        builder.ToTable("chat_room_members");
        builder.HasIndex(m => new { m.RoomId, m.UserId }).IsUnique();
        builder.HasIndex(m => m.UserId);
    }
}

internal sealed class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable("chat_messages");
        builder.Property(m => m.Content).HasMaxLength(2000);
        builder.Property(m => m.AttachmentUrl).HasMaxLength(500);
        builder.Property(m => m.AttachmentName).HasMaxLength(255);
        builder.Property(m => m.AttachmentType).HasMaxLength(100);
        builder.Ignore(m => m.Preview);
        builder.HasIndex(m => new { m.RoomId, m.CreatedAt });
    }
}

/// <summary>
/// Theo dõi người dùng đang online (FR-CHAT-03). Đếm số kết nối SignalR theo user — một người mở nhiều tab vẫn đúng.
/// Singleton trong bộ nhớ: đủ cho Modular Monolith một instance; scale-out thì thay bằng Redis.
/// </summary>
internal sealed class PresenceTracker : IChatModuleApi
{
    private readonly ConcurrentDictionary<long, int> _connections = new();

    public bool IsOnline(long userId) => _connections.TryGetValue(userId, out var count) && count > 0;

    /// <summary>Trả về true nếu đây là kết nối đầu tiên (vừa chuyển sang online).</summary>
    public bool Connected(long userId) => _connections.AddOrUpdate(userId, 1, (_, c) => c + 1) == 1;

    /// <summary>Trả về true nếu đây là kết nối cuối cùng (vừa chuyển sang offline).</summary>
    public bool Disconnected(long userId)
    {
        while (true)
        {
            if (!_connections.TryGetValue(userId, out var count)) return false;
            if (count <= 1)
            {
                if (_connections.TryRemove(new KeyValuePair<long, int>(userId, count))) return true;
            }
            else if (_connections.TryUpdate(userId, count - 1, count))
            {
                return false;
            }
        }
    }
}

/// <summary>
/// Hub realtime /hubs/chat. Server đẩy: "message" (tin mới), "read" (đối phương đã xem), "presence" (online/offline).
/// Gửi tin đi qua REST để dùng chung validate, kiểm duyệt và lưu trữ.
/// </summary>
[Authorize]
internal sealed class ChatHub(PresenceTracker presence) : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (long.TryParse(Context.UserIdentifier, out var userId) && presence.Connected(userId))
            await Clients.Others.SendAsync("presence", new { userId, online = true });
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (long.TryParse(Context.UserIdentifier, out var userId) && presence.Disconnected(userId))
            await Clients.Others.SendAsync("presence", new { userId, online = false });
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>Đang gõ… — chuyển tiếp cho người còn lại.</summary>
    public Task Typing(long recipientUserId) =>
        Clients.User(recipientUserId.ToString()).SendAsync("typing", new { userId = Context.UserIdentifier });
}
