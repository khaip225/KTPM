namespace TutorMatch.Modules.Reviews.Contracts;

/// <summary>
/// Service contract (SOA) của module Reviews: các module khác chỉ được gọi Reviews qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface IReviewsModuleApi;
