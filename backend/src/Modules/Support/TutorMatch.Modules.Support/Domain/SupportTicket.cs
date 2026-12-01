using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Support.Domain;

internal enum TicketStatus
{
    Open,
    InProgress,
    Resolved,
    Closed,
}

internal enum TicketPriority
{
    Low,
    Normal,
    High,
    Urgent,
}

internal enum TicketCategory
{
    Account,
    Class,
    Payment,
    Report,
    Technical,
    Other,
}

internal static class TicketErrors
{
    public static readonly Error NotFound = Error.NotFound("Ticket.NotFound", "Không tìm thấy yêu cầu hỗ trợ.");
    public static readonly Error Closed = Error.Conflict("Ticket.Closed", "Yêu cầu đã đóng, vui lòng tạo yêu cầu mới.");
}

/// <summary>Yêu cầu hỗ trợ ("Hộp thư cứu cánh" — UC12, FR-TICKET). Aggregate gồm các tin nhắn trao đổi.</summary>
internal sealed class SupportTicket : AggregateRoot
{
    private readonly List<TicketMessage> _messages = [];

    private SupportTicket()
    {
    }

    public long OwnerUserId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public TicketCategory Category { get; private set; }

    public TicketPriority Priority { get; private set; }

    public TicketStatus Status { get; private set; }

    public long? AssignedAdminId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime LastActivityAt { get; private set; }

    public IReadOnlyCollection<TicketMessage> Messages => _messages;

    public static SupportTicket Open(long ownerId, string title, TicketCategory category, string content, TicketAttachment? attachment, DateTime now)
    {
        var ticket = new SupportTicket
        {
            OwnerUserId = ownerId,
            Title = title.Trim(),
            Category = category,
            // Khiếu nại thanh toán / báo cáo vi phạm ưu tiên cao hơn mặc định.
            Priority = category is TicketCategory.Payment or TicketCategory.Report ? TicketPriority.High : TicketPriority.Normal,
            Status = TicketStatus.Open,
            CreatedAt = now,
            LastActivityAt = now,
        };
        ticket._messages.Add(TicketMessage.Create(ownerId, false, content, attachment, now));
        return ticket;
    }

    public Result AddMessage(long senderId, bool fromAdmin, string? content, TicketAttachment? attachment, DateTime now)
    {
        if (Status == TicketStatus.Closed) return TicketErrors.Closed;
        _messages.Add(TicketMessage.Create(senderId, fromAdmin, content, attachment, now));
        LastActivityAt = now;

        if (fromAdmin)
        {
            AssignedAdminId ??= senderId;
            if (Status == TicketStatus.Open) Status = TicketStatus.InProgress;
        }
        else if (Status == TicketStatus.Resolved)
        {
            Status = TicketStatus.InProgress; // người dùng phản hồi lại → mở lại xử lý
        }

        return Result.Success();
    }

    public void Update(TicketStatus? status, TicketPriority? priority, long adminId, DateTime now)
    {
        if (status is { } s) Status = s;
        if (priority is { } p) Priority = p;
        AssignedAdminId ??= adminId;
        LastActivityAt = now;
    }

    public void CloseByOwner(DateTime now)
    {
        Status = TicketStatus.Closed;
        LastActivityAt = now;
    }
}

internal sealed record TicketAttachment(string Url, string FileName);

internal sealed class TicketMessage : Entity
{
    private TicketMessage()
    {
    }

    public long TicketId { get; private set; }

    public long SenderUserId { get; private set; }

    public bool FromAdmin { get; private set; }

    public string? Content { get; private set; }

    public string? AttachmentUrl { get; private set; }

    public string? AttachmentName { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static TicketMessage Create(long senderId, bool fromAdmin, string? content, TicketAttachment? attachment, DateTime now) => new()
    {
        SenderUserId = senderId,
        FromAdmin = fromAdmin,
        Content = string.IsNullOrWhiteSpace(content) ? null : content.Trim(),
        AttachmentUrl = attachment?.Url,
        AttachmentName = attachment?.FileName,
        CreatedAt = now,
    };
}
