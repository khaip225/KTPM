namespace TutorMatch.Modules.Catalog.Contracts;

/// <summary>
/// Service contract (SOA) của module Catalog: các module khác chỉ được gọi Catalog qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface ICatalogModuleApi;
