namespace TutorMatch.Modules.Catalog.Contracts;

/// <summary>
/// Service contract (SOA) của module Catalog: các module khác chỉ được gọi Catalog qua interface này
/// — không truy cập DB/class nội bộ.
/// </summary>
public interface ICatalogModuleApi
{
    /// <summary>Lấy thông tin các môn học theo Id (môn không tồn tại sẽ không có trong kết quả).</summary>
    Task<IReadOnlyList<SubjectSummary>> GetSubjectsAsync(
        IReadOnlyCollection<long> subjectIds, CancellationToken cancellationToken = default);

    /// <summary>Tìm môn theo mã (vd. "MATH") — dùng khi seed dữ liệu mẫu.</summary>
    Task<IReadOnlyList<SubjectSummary>> GetSubjectsByCodesAsync(
        IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default);
}

public sealed record SubjectSummary(long Id, string Name, string Code, long CategoryId, bool IsActive);
