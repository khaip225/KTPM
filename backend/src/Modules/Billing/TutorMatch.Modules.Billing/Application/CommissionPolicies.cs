namespace TutorMatch.Modules.Billing.Application;

internal sealed class BillingOptions
{
    public const string SectionName = "Billing";

    /// <summary>Chính sách tính hoa hồng: "FirstMonthPercentage" (mặc định) hoặc "Tiered".</summary>
    public string CommissionPolicy { get; init; } = "FirstMonthPercentage";

    /// <summary>Tỉ lệ hoa hồng trên doanh thu tháng đầu (FR-COM-01).</summary>
    public decimal CommissionRate { get; init; } = 0.12m;

    /// <summary>Số buổi/tháng giả định khi gia sư chưa xếp lịch đủ tháng đầu.</summary>
    public int DefaultSessionsPerMonth { get; init; } = 8;

    /// <summary>Hạn thanh toán hoa hồng (ngày) kể từ khi lớp chính thức.</summary>
    public int CommissionDueDays { get; init; } = 14;

    /// <summary>Hạn đóng học phí (ngày) kể từ ngày thu.</summary>
    public int TuitionDueDays { get; init; } = 5;
}

internal sealed record CommissionQuote(decimal BaseAmount, decimal Rate, string PolicyName);

/// <summary>
/// Strategy tính hoa hồng (FR-COM-01). Đổi chính sách kinh doanh chỉ cần thêm class mới + đổi cấu hình,
/// không sửa luồng tạo hoa hồng.
/// </summary>
internal interface ICommissionPolicy
{
    string Name { get; }

    CommissionQuote Quote(decimal feePerSession, int firstMonthSessions);
}

/// <summary>Mặc định: 12% doanh thu tháng đầu.</summary>
internal sealed class FirstMonthPercentagePolicy(BillingOptions options) : ICommissionPolicy
{
    public string Name => "FirstMonthPercentage";

    public CommissionQuote Quote(decimal feePerSession, int firstMonthSessions) =>
        new(feePerSession * firstMonthSessions, options.CommissionRate, Name);
}

/// <summary>Bậc thang: doanh thu tháng đầu càng cao, tỉ lệ càng thấp (khuyến khích lớp nhiều buổi).</summary>
internal sealed class TieredPolicy : ICommissionPolicy
{
    public string Name => "Tiered";

    public CommissionQuote Quote(decimal feePerSession, int firstMonthSessions)
    {
        var revenue = feePerSession * firstMonthSessions;
        var rate = revenue switch
        {
            >= 5_000_000m => 0.08m,
            >= 2_000_000m => 0.10m,
            _ => 0.12m,
        };
        return new CommissionQuote(revenue, rate, Name);
    }
}

internal sealed class CommissionPolicyResolver(IEnumerable<ICommissionPolicy> policies, BillingOptions options)
{
    public ICommissionPolicy Current =>
        policies.FirstOrDefault(p => string.Equals(p.Name, options.CommissionPolicy, StringComparison.OrdinalIgnoreCase))
        ?? policies.First(p => p is FirstMonthPercentagePolicy);
}
