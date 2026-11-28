namespace TutorMatch.Modules.Moderation.Contracts;

/// <summary>
/// Service contract (SOA) của module Moderation: các module khác chỉ được gọi Moderation qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface IModerationModuleApi;
