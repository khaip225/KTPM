using Microsoft.AspNetCore.Http;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Security;

namespace TutorMatch.Infrastructure.Shared.Services;

internal sealed class HttpRequestContext(IHttpContextAccessor httpContextAccessor) : IRequestContext
{
    public string? IpAddress => httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}

internal sealed class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
}

/// <summary>Đọc thông tin người dùng hiện tại từ JWT claims của HttpContext.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private System.Security.Claims.ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public long? UserId =>
        long.TryParse(Principal?.FindFirst(TutorMatchClaims.Subject)?.Value, out var id) ? id : null;

    public string? Role => Principal?.FindFirst(TutorMatchClaims.Role)?.Value;

    public bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;
}
