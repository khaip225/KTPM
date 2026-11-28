namespace TutorMatch.Modules.Classroom.Contracts;

/// <summary>
/// Service contract (SOA) của module Classroom: các module khác chỉ được gọi Classroom qua interface này
/// hoặc lắng nghe integration event công bố trong project Contracts — không truy cập DB/class nội bộ.
/// </summary>
public interface IClassroomModuleApi;
