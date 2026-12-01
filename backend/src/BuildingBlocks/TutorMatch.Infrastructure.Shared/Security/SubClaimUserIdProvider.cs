using Microsoft.AspNetCore.SignalR;

namespace TutorMatch.Infrastructure.Shared.Security;

/// <summary>SignalR gửi tin tới "user" theo Id trong claim sub của JWT (Clients.User("42")).</summary>
public sealed class SubClaimUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => connection.User?.FindFirst(TutorMatchClaims.Subject)?.Value;
}
