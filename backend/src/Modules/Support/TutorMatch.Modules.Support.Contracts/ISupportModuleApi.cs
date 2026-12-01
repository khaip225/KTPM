using TutorMatch.Application.Abstractions.Events;

namespace TutorMatch.Modules.Support.Contracts;

/// <summary>Service contract của module Support (FR-TICKET).</summary>
public interface ISupportModuleApi
{
    Task<int> CountOpenTicketsAsync(CancellationToken cancellationToken = default);
}

/// <summary>FR-TICKET-04: admin tiếp nhận / cập nhật / trả lời ticket → báo người gửi.</summary>
public sealed record TicketUpdatedIntegrationEvent(long TicketId, long OwnerUserId, string Title, string Status, string? AdminMessage)
    : IntegrationEvent;
