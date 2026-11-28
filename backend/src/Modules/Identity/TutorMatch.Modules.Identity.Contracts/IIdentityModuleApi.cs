namespace TutorMatch.Modules.Identity.Contracts;

/// <summary>
/// Service contract (SOA) của module Identity: các module khác chỉ được gọi Identity qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface IIdentityModuleApi;
