namespace TutorMatch.Modules.Matching.Contracts;

/// <summary>
/// Service contract (SOA) của module Matching: các module khác chỉ được gọi Matching qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface IMatchingModuleApi;
