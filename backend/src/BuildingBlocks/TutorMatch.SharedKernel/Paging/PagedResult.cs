namespace TutorMatch.SharedKernel.Paging;

/// <summary>Tham số phân trang (bắt buộc cho mọi API danh sách — NFR hiệu năng).</summary>
public sealed record PageRequest
{
    public const int MaxPageSize = 100;

    public PageRequest(int page = 1, int pageSize = 20)
    {
        Page = Math.Max(1, page);
        PageSize = Math.Clamp(pageSize, 1, MaxPageSize);
    }

    public int Page { get; }

    public int PageSize { get; }

    public int Skip => (Page - 1) * PageSize;
}

/// <summary>Kết quả phân trang trả về cho FE: <c>{ items, page, pageSize, total, totalPages }</c>.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);

    public static PagedResult<T> Empty(PageRequest request) => new([], request.Page, request.PageSize, 0);
}
