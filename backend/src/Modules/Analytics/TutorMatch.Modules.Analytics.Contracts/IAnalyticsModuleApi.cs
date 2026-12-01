namespace TutorMatch.Modules.Analytics.Contracts;

/// <summary>Service contract của module Analytics (FR-DASH, system_logs).</summary>
public interface IAnalyticsModuleApi
{
    /// <summary>Nhật ký thao tác gần nhất của một người dùng (màn chi tiết người dùng của admin).</summary>
    Task<IReadOnlyList<ActivityLogItem>> GetUserActivityAsync(long userId, int take = 20, CancellationToken cancellationToken = default);
}

public sealed record ActivityLogItem(string Action, string Module, string? Description, string? IpAddress, DateTime CreatedAt);
