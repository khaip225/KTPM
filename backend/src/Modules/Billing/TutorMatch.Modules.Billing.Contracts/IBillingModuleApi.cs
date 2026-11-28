namespace TutorMatch.Modules.Billing.Contracts;

/// <summary>
/// Service contract (SOA) của module Billing: các module khác chỉ được gọi Billing qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface IBillingModuleApi;
