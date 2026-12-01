using TutorMatch.SharedKernel.Primitives;

namespace TutorMatch.Modules.Analytics.Domain;

/// <summary>Nhật ký thao tác hệ thống (bảng system_logs) — ghi tự động qua AuditBehavior của pipeline Mediator.</summary>
internal sealed class SystemLog : Entity
{
    private SystemLog()
    {
    }

    public long? UserId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string Module { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string? IpAddress { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static SystemLog Record(long? userId, string action, string module, string? description, string? ip, DateTime now) => new()
    {
        UserId = userId,
        Action = action.Length > 100 ? action[..100] : action,
        Module = module.Length > 50 ? module[..50] : module,
        Description = description,
        IpAddress = ip,
        CreatedAt = now,
    };
}
