namespace TutorMatch.Modules.Chat.Contracts;

/// <summary>
/// Service contract (SOA) của module Chat: các module khác chỉ được gọi Chat qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface IChatModuleApi;
