using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Moderation.Contracts;

namespace TutorMatch.Modules.Moderation.Application;

/// <summary>Strategy phân tích sắc thái review (FR-MOD-02).</summary>
internal interface ISentimentAnalyzer
{
    Task<SentimentResult> AnalyzeAsync(string? content, int stars, CancellationToken cancellationToken);
}

/// <summary>
/// Thuật toán luật đơn giản cho tiếng Việt: đếm từ tích cực / tiêu cực, so với số sao.
/// Mâu thuẫn rõ (5 sao nhưng chê, 1 sao nhưng khen) hoặc dấu hiệu spam → cần duyệt tay.
/// </summary>
internal sealed partial class RuleBasedSentimentAnalyzer : ISentimentAnalyzer
{
    private static readonly string[] Positive =
    [
        "tốt", "hay", "nhiệt tình", "dễ hiểu", "tuyệt vời", "tận tâm", "hài lòng", "cảm ơn", "xuất sắc", "chu đáo",
        "đúng giờ", "kiên nhẫn", "tiến bộ", "giỏi", "thân thiện", "recommend", "yêu thích", "rõ ràng",
    ];

    private static readonly string[] Negative =
    [
        "tệ", "kém", "chán", "muộn", "trễ", "không hiểu", "thất vọng", "lừa", "bỏ dạy", "thô lỗ", "khó chịu", "dở",
        "vô trách nhiệm", "cáu", "không đến", "không nhiệt tình", "lãng phí", "không hài lòng",
    ];

    [GeneratedRegex(@"(.)\1{5,}")]
    private static partial Regex RepeatedChars();

    public Task<SentimentResult> AnalyzeAsync(string? content, int stars, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(content))
            return Task.FromResult(new SentimentResult(0, false, null, "rule-based"));

        var text = content.ToLower(CultureInfo.GetCultureInfo("vi-VN"));
        // "không hài lòng"/"không nhiệt tình" chứa từ tích cực → trừ các cụm phủ định trước khi đếm.
        var negativeHits = Negative.Sum(w => Count(text, w));
        var cleaned = Negative.Aggregate(text, (t, w) => t.Replace(w, " "));
        var positiveHits = Positive.Sum(w => Count(cleaned, w));

        var total = positiveHits + negativeHits;
        var score = total == 0 ? 0m : Math.Round((decimal)(positiveHits - negativeHits) / total, 2);

        string? reason = null;
        if (stars >= 4 && score <= -0.5m) reason = $"Đánh giá {stars} sao nhưng nội dung tiêu cực";
        else if (stars <= 2 && score >= 0.5m) reason = $"Đánh giá {stars} sao nhưng nội dung tích cực";
        else if (RepeatedChars().IsMatch(text)) reason = "Dấu hiệu spam (ký tự lặp lại)";
        else if (text.Split(' ', StringSplitOptions.RemoveEmptyEntries).GroupBy(w => w).Any(g => g.Count() >= 6 && g.Key.Length > 1))
            reason = "Dấu hiệu spam (từ lặp lại nhiều lần)";

        return Task.FromResult(new SentimentResult(score, reason is not null, reason, "rule-based"));
    }

    private static int Count(string text, string word) =>
        Regex.Matches(text, $@"(?<![\p{{L}}]){Regex.Escape(word)}(?![\p{{L}}])").Count;
}

/// <summary>
/// Dùng Gemini khi có API key (Adapter IAiTextGenerator); lỗi hoặc chưa cấu hình → quay về thuật toán luật.
/// Đây là Strategy kết hợp Fallback — nghiệp vụ Reviews không cần biết AI có bật hay không.
/// </summary>
internal sealed class AiSentimentAnalyzer(IAiTextGenerator ai, RuleBasedSentimentAnalyzer fallback) : ISentimentAnalyzer
{
    public async Task<SentimentResult> AnalyzeAsync(string? content, int stars, CancellationToken cancellationToken)
    {
        var ruleBased = await fallback.AnalyzeAsync(content, stars, cancellationToken);
        if (!ai.IsEnabled || string.IsNullOrWhiteSpace(content)) return ruleBased;

        var prompt = $$"""
            Bạn là hệ thống kiểm duyệt đánh giá gia sư. Học viên chấm {{stars}}/5 sao với nội dung:
            "{{content}}"
            Trả về DUY NHẤT JSON: {"score": số từ -1 đến 1 thể hiện sắc thái, "suspicious": true nếu số sao mâu thuẫn với nội dung hoặc là spam, "reason": "lý do ngắn bằng tiếng Việt"}
            """;
        var answer = await ai.GenerateAsync(prompt, cancellationToken);
        if (answer is null) return ruleBased;

        try
        {
            var json = answer[answer.IndexOf('{')..(answer.LastIndexOf('}') + 1)];
            using var doc = JsonDocument.Parse(json);
            var score = Math.Clamp(doc.RootElement.GetProperty("score").GetDecimal(), -1, 1);
            var suspicious = doc.RootElement.GetProperty("suspicious").GetBoolean() || ruleBased.IsSuspicious;
            var reason = doc.RootElement.TryGetProperty("reason", out var r) ? r.GetString() : null;
            return new SentimentResult(Math.Round(score, 2), suspicious, suspicious ? reason ?? ruleBased.Reason : null, "gemini");
        }
        catch (Exception ex) when (ex is JsonException or ArgumentOutOfRangeException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return ruleBased;
        }
    }
}
