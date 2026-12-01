using TutorMatch.Modules.Billing.Contracts;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Matching.Contracts;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.Modules.Reviews.Contracts;
using static TutorMatch.Modules.Analytics.Application.VndFormat;

namespace TutorMatch.Modules.Analytics.Application;

internal static class VndFormat
{
    private static readonly System.Globalization.CultureInfo Vi = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");

    public static string Vnd(decimal amount) => amount.ToString("N0", Vi);
}

/// <summary>Một gợi ý vận hành (FR-DASH-ADMIN-03 "AI gợi ý").</summary>
internal sealed record Insight(string Category, string Severity, string Title, string Detail);

/// <summary>Toàn bộ số liệu thô mà các luật gợi ý cần — gom một lần từ contract các module.</summary>
internal sealed record PlatformSnapshot(
    UserStats Users,
    MatchingStats Matching,
    ClassroomStats Classroom,
    RevenueStats Revenue,
    ReviewStats Reviews,
    int OpenTickets,
    IReadOnlyDictionary<long, int> TutorsBySubject,
    IReadOnlyDictionary<long, string> SubjectNames);

/// <summary>Strategy: mỗi luật phân tích một khía cạnh; thêm luật mới chỉ cần đăng ký thêm class.</summary>
internal interface IInsightRule
{
    IEnumerable<Insight> Evaluate(PlatformSnapshot s);
}

/// <summary>Cung – cầu theo môn: nhiều bài đăng mở nhưng ít gia sư dạy môn đó.</summary>
internal sealed class SupplyDemandRule : IInsightRule
{
    public IEnumerable<Insight> Evaluate(PlatformSnapshot s)
    {
        foreach (var (subjectId, openPosts) in s.Matching.OpenPostsBySubject.OrderByDescending(x => x.Value))
        {
            var tutors = s.TutorsBySubject.GetValueOrDefault(subjectId);
            var name = s.SubjectNames.GetValueOrDefault(subjectId) ?? $"Môn #{subjectId}";
            if (openPosts >= 2 && tutors < openPosts)
                yield return new Insight("Tuyển gia sư", "warning", $"Thiếu gia sư môn {name}",
                    $"{openPosts} bài đăng đang mở nhưng chỉ có {tutors} gia sư dạy môn này. Nên đẩy chiến dịch tuyển gia sư {name}.");
        }
    }
}

/// <summary>Khung giờ cao điểm học viên đăng bài → gợi ý giờ đẩy thông báo.</summary>
internal sealed class PeakHourRule : IInsightRule
{
    public IEnumerable<Insight> Evaluate(PlatformSnapshot s)
    {
        if (s.Matching.PostsByHourOfDay.Count == 0) yield break;
        var peak = s.Matching.PostsByHourOfDay.OrderByDescending(x => x.Value).First();
        yield return new Insight("Marketing", "info", $"Cao điểm đăng bài: {peak.Key}h–{peak.Key + 1}h",
            $"{peak.Value} bài đăng được tạo trong khung giờ này. Nên gửi thông báo gợi ý gia sư trước {peak.Key}h để tăng tỉ lệ ghép.");
    }
}

/// <summary>Tỉ lệ ghép thành công thấp.</summary>
internal sealed class MatchRateRule : IInsightRule
{
    public IEnumerable<Insight> Evaluate(PlatformSnapshot s)
    {
        if (s.Matching.TotalPosts < 3) yield break;
        var rate = (decimal)s.Matching.MatchedPosts / s.Matching.TotalPosts;
        if (rate < 0.3m)
            yield return new Insight("Ghép cặp", "warning", $"Tỉ lệ ghép thành công thấp ({rate:P0})",
                "Nhiều bài đăng chưa tìm được gia sư. Cân nhắc nới tiêu chí gợi ý hoặc nhắc gia sư ứng tuyển.");
        else
            yield return new Insight("Ghép cặp", "success", $"Tỉ lệ ghép thành công {rate:P0}", "Hiệu quả ghép cặp đang tốt.");
    }
}

internal sealed class CommissionRule : IInsightRule
{
    public IEnumerable<Insight> Evaluate(PlatformSnapshot s)
    {
        if (s.Revenue.TotalCommissionOverdue > 0)
            yield return new Insight("Doanh thu", "danger", $"Hoa hồng quá hạn: {Vnd(s.Revenue.TotalCommissionOverdue)}đ",
                "Có gia sư chưa thanh toán hoa hồng đúng hạn. Kiểm tra mục Doanh thu để nhắc hoặc xử lý.");
    }
}

internal sealed class QualityRule : IInsightRule
{
    public IEnumerable<Insight> Evaluate(PlatformSnapshot s)
    {
        if (s.Reviews.OpenReports > 0)
            yield return new Insight("Chất lượng", "warning", $"{s.Reviews.OpenReports} báo cáo đánh giá chưa xử lý",
                "Xử lý sớm để bảo vệ uy tín gia sư và học viên.");
        if (s.Reviews.TotalReviews >= 3 && s.Reviews.AverageRating < 3.5m)
            yield return new Insight("Chất lượng", "warning", $"Điểm đánh giá trung bình thấp ({s.Reviews.AverageRating:0.0}/5)",
                "Nên rà soát các gia sư có điểm thấp và cung cấp hướng dẫn giảng dạy.");
        if (s.Users.PendingKyc > 0)
            yield return new Insight("Vận hành", "info", $"{s.Users.PendingKyc} hồ sơ KYC chờ duyệt",
                "Gia sư chưa được duyệt KYC sẽ không thể nhận lớp.");
        if (s.OpenTickets > 0)
            yield return new Insight("Hỗ trợ", "info", $"{s.OpenTickets} yêu cầu hỗ trợ đang mở", "Phản hồi trong 24h để đảm bảo trải nghiệm.");
    }
}

/// <summary>Gợi ý cho gia sư (FR-DASH-TUTOR-03): so học phí với mặt bằng thị trường, khung giờ có nhu cầu.</summary>
internal static class TutorAdvisor
{
    public static IEnumerable<Insight> Advise(
        TutorCandidate? tutor, MatchingStats market, TutorTeachingStats teaching, IReadOnlyDictionary<long, string> subjectNames)
    {
        if (tutor is null) yield break;

        foreach (var subjectId in tutor.SubjectIds)
        {
            if (!market.MedianPreferredFeeBySubject.TryGetValue(subjectId, out var median) || median <= 0) continue;
            var name = subjectNames.GetValueOrDefault(subjectId) ?? $"môn #{subjectId}";
            var diff = (tutor.TeachingFee - median) / median;
            if (diff > 0.2m)
                yield return new Insight("Học phí", "warning", $"Học phí cao hơn thị trường môn {name}",
                    $"Học viên mong muốn trung bình {Vnd(median)}đ/buổi, bạn đang để {Vnd(tutor.TeachingFee)}đ. Giảm nhẹ có thể tăng tỉ lệ được chọn.");
            else if (diff < -0.2m)
                yield return new Insight("Học phí", "info", $"Có thể tăng học phí môn {name}",
                    $"Mặt bằng học viên chấp nhận khoảng {Vnd(median)}đ/buổi, cao hơn mức {Vnd(tutor.TeachingFee)}đ của bạn.");
        }

        foreach (var subjectId in tutor.SubjectIds)
        {
            var open = market.OpenPostsBySubject.GetValueOrDefault(subjectId);
            if (open > 0)
                yield return new Insight("Cơ hội", "success", $"{open} bài đăng môn {subjectNames.GetValueOrDefault(subjectId)} đang mở",
                    "Vào mục Tìm lớp dạy để ứng tuyển sớm.");
        }

        if (market.PostsByHourOfDay.Count > 0)
        {
            var peak = market.PostsByHourOfDay.OrderByDescending(x => x.Value).First().Key;
            yield return new Insight("Thời gian", "info", $"Học viên hoạt động nhiều lúc {peak}h",
                "Bật thông báo và phản hồi yêu cầu trong khung giờ này để tăng tỉ lệ phản hồi.");
        }

        if (tutor.TotalReviews == 0)
            yield return new Insight("Uy tín", "info", "Chưa có đánh giá", "Nhắc học viên đánh giá sau vài buổi học để tăng thứ hạng gợi ý.");
        if (!tutor.IsKycVerified)
            yield return new Insight("Uy tín", "danger", "Chưa xác thực KYC", "Hoàn tất KYC để được nhận lớp và hiển thị tích xanh.");
        if (teaching.CancelledSessions > 0 && teaching.CompletedSessions > 0
            && (decimal)teaching.CancelledSessions / (teaching.CompletedSessions + teaching.CancelledSessions) > 0.2m)
            yield return new Insight("Uy tín", "warning", "Tỉ lệ huỷ buổi học cao", "Tỉ lệ huỷ trên 20% có thể ảnh hưởng đánh giá đúng giờ.");
    }
}
