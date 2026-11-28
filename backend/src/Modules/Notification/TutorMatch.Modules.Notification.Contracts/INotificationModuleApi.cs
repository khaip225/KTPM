namespace TutorMatch.Modules.Notification.Contracts;

/// <summary>
/// Service contract (SOA) của module Notification: các module khác chỉ được gọi Notification qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface INotificationModuleApi;
