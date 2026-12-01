using Microsoft.Extensions.Options;
using TutorMatch.Modules.Matching.Domain;
using TutorMatch.Modules.Profiles.Contracts;

namespace TutorMatch.Modules.Matching.Application.Ranking;

/// <summary>Bối cảnh chấm điểm: học viên cần gì (môn, ngân sách, vị trí, hình thức).</summary>
internal sealed record MatchContext(
    long? SubjectId = null,
    decimal? Budget = null,
    decimal? Latitude = null,
    decimal? Longitude = null,
    TeachingMode? Mode = null);

/// <summary>Trọng số thuật toán (appsettings "Matching:Weights") — đổi cấu hình không cần sửa code.</summary>
internal sealed class MatchingOptions
{
    public const string SectionName = "Matching";

    public Dictionary<string, decimal> Weights { get; init; } = new()
    {
        ["distance"] = 0.30m,
        ["rating"] = 0.25m,
        ["fee"] = 0.20m,
        ["response"] = 0.15m,
        ["experience"] = 0.10m,
    };

    /// <summary>Bán kính (km) mà điểm khoảng cách giảm về 0.</summary>
    public decimal MaxDistanceKm { get; init; } = 15;

    /// <summary>Điểm cộng cho gia sư có tích xanh (KYC).</summary>
    public decimal TrustedBonus { get; init; } = 5;
}

/// <summary>
/// Strategy pattern: mỗi tiêu chí chấm điểm (0–100) là một chiến lược độc lập, đăng ký qua DI.
/// Thêm tiêu chí mới (vd. lịch rảnh trùng khớp) = thêm 1 class, không sửa TutorRanker.
/// </summary>
internal interface IScoringStrategy
{
    /// <summary>Khoá trọng số trong cấu hình, vd. "distance".</summary>
    string Key { get; }

    decimal Score(TutorCandidate tutor, MatchContext context);
}

internal sealed class DistanceScoring(IOptions<MatchingOptions> options) : IScoringStrategy
{
    public string Key => "distance";

    public decimal Score(TutorCandidate tutor, MatchContext context)
    {
        // Học viên muốn học online → khoảng cách không quan trọng.
        if (context.Mode == TeachingMode.Online) return 100;
        // Học viên không cho biết vị trí → mọi gia sư điểm trung tính (không thiên vị gia sư online).
        if (context.Latitude is null || context.Longitude is null) return 50;
        // Gia sư chỉ dạy online → học viên học online được, không phụ thuộc khoảng cách.
        if (tutor.TeachingMode == nameof(TeachingMode.Online)) return 100;

        var km = Geo.DistanceKm(context.Latitude, context.Longitude, tutor.Latitude, tutor.Longitude);
        if (km is null) return 50; // gia sư thiếu toạ độ → điểm trung tính
        return Math.Max(0, 1 - km.Value / options.Value.MaxDistanceKm) * 100;
    }
}

internal sealed class RatingScoring : IScoringStrategy
{
    public string Key => "rating";

    /// <summary>Gia sư ít đánh giá được kéo về mức trung tính 50 để tránh "1 đánh giá 5 sao" đứng đầu.</summary>
    public decimal Score(TutorCandidate tutor, MatchContext context)
    {
        var confidence = Math.Min(1m, tutor.TotalReviews / 5m);
        return confidence * tutor.RatingAvg * 20 + (1 - confidence) * 50;
    }
}

internal sealed class FeeScoring : IScoringStrategy
{
    public string Key => "fee";

    public decimal Score(TutorCandidate tutor, MatchContext context)
    {
        if (context.Budget is not { } budget || budget <= 0) return 50;
        if (tutor.TeachingFee <= budget) return 100;
        return Math.Max(0, 1 - (tutor.TeachingFee - budget) / budget) * 100;
    }
}

internal sealed class ResponseScoring : IScoringStrategy
{
    public string Key => "response";

    public decimal Score(TutorCandidate tutor, MatchContext context) =>
        tutor.ResponseRate > 0 ? Math.Min(100, tutor.ResponseRate) : 50;
}

internal sealed class ExperienceScoring : IScoringStrategy
{
    public string Key => "experience";

    public decimal Score(TutorCandidate tutor, MatchContext context) =>
        Math.Min(1m, tutor.ExperienceYears / 5m) * 100;
}

internal sealed record RankedTutor(
    TutorCandidate Tutor, decimal Score, IReadOnlyDictionary<string, decimal> Breakdown, decimal? DistanceKm);

/// <summary>
/// FR-MATCH-02 — Auto-ranking theo thuật toán trọng số: score = Σ wᵢ·sᵢ (+ điểm thưởng tích xanh).
/// </summary>
internal sealed class TutorRanker(IEnumerable<IScoringStrategy> strategies, IOptions<MatchingOptions> options)
{
    public IReadOnlyList<RankedTutor> Rank(IEnumerable<TutorCandidate> candidates, MatchContext context)
    {
        var weights = options.Value.Weights;
        var strategyList = strategies.ToList();

        return candidates
            .Select(tutor =>
            {
                var breakdown = strategyList.ToDictionary(s => s.Key, s => Math.Round(s.Score(tutor, context), 2));
                var total = breakdown.Sum(b => b.Value * weights.GetValueOrDefault(b.Key));
                if (tutor.TrustedBadge) total += options.Value.TrustedBonus;

                var km = Geo.DistanceKm(context.Latitude, context.Longitude, tutor.Latitude, tutor.Longitude);
                return new RankedTutor(tutor, Math.Round(Math.Min(100, total), 2), breakdown, km is null ? null : Math.Round(km.Value, 1));
            })
            .OrderByDescending(r => r.Score)
            .ThenByDescending(r => r.Tutor.RatingAvg)
            .ToList();
    }
}

/// <summary>Khoảng cách Haversine giữa 2 toạ độ GPS (km).</summary>
internal static class Geo
{
    private const double EarthRadiusKm = 6371;

    public static decimal? DistanceKm(decimal? lat1, decimal? lng1, decimal? lat2, decimal? lng2)
    {
        if (lat1 is null || lng1 is null || lat2 is null || lng2 is null) return null;

        double ToRad(decimal deg) => (double)deg * Math.PI / 180;
        var dLat = ToRad(lat2.Value - lat1.Value);
        var dLng = ToRad(lng2.Value - lng1.Value);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(ToRad(lat1.Value)) * Math.Cos(ToRad(lat2.Value)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return (decimal)(EarthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a)));
    }
}
