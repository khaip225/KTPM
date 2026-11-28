namespace TutorMatch.Modules.Analytics.Contracts;

/// <summary>
/// Service contract (SOA) của module Analytics: các module khác chỉ được gọi Analytics qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface IAnalyticsModuleApi;
