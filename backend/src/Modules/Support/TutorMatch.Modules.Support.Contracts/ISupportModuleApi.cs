namespace TutorMatch.Modules.Support.Contracts;

/// <summary>
/// Service contract (SOA) của module Support: các module khác chỉ được gọi Support qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface ISupportModuleApi;
