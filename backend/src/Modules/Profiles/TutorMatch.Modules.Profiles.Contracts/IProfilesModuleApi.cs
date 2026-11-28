namespace TutorMatch.Modules.Profiles.Contracts;

/// <summary>
/// Service contract (SOA) của module Profiles: các module khác chỉ được gọi Profiles qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface IProfilesModuleApi;
