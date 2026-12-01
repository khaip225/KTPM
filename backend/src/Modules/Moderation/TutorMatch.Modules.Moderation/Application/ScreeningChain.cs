using System.Text.RegularExpressions;
using TutorMatch.Modules.Moderation.Contracts;

namespace TutorMatch.Modules.Moderation.Application;

/// <summary>Kết quả tích luỹ khi văn bản đi qua chuỗi luật.</summary>
internal sealed class ScreeningContext(string text)
{
    public string Text { get; } = text;

    public string Normalized { get; } = text.ToLowerInvariant();

    public List<string> Reasons { get; } = [];

    public List<string> Matches { get; } = [];

    public void Flag(string reason, IEnumerable<string> matches)
    {
        if (!Reasons.Contains(reason)) Reasons.Add(reason);
        foreach (var m in matches.Where(m => !Matches.Contains(m))) Matches.Add(m);
    }
}

/// <summary>
/// Chain of Responsibility (FR-MOD-01, BR-01): mỗi luật kiểm tra một loại vi phạm rồi chuyển tiếp
/// cho luật kế tiếp. Thêm luật mới = thêm 1 class, không sửa luật cũ (Open/Closed).
/// </summary>
internal abstract class ScreeningRule
{
    private ScreeningRule? _next;

    /// <summary>Thứ tự trong chuỗi (nhỏ chạy trước).</summary>
    public abstract int Order { get; }

    public ScreeningRule SetNext(ScreeningRule next)
    {
        _next = next;
        return next;
    }

    public void Handle(ScreeningContext context)
    {
        Inspect(context);
        _next?.Handle(context);
    }

    protected abstract void Inspect(ScreeningContext context);
}

/// <summary>Số điện thoại viết bằng số (0905 123 456, +84.905...) hoặc bằng chữ ("không chín không năm...").</summary>
internal sealed partial class PhoneNumberRule : ScreeningRule
{
    public override int Order => 10;

    [GeneratedRegex(@"(?<!\d)(?:\+?84|0)(?:[\s.\-]?\d){8,10}(?!\d)")]
    private static partial Regex DigitPhone();

    [GeneratedRegex(@"(?:\b(?:không|một|hai|ba|bốn|năm|sáu|bảy|tám|chín|mốt|lăm)\b[\s,.\-]*){7,}", RegexOptions.IgnoreCase)]
    private static partial Regex WordPhone();

    protected override void Inspect(ScreeningContext context)
    {
        var matches = DigitPhone().Matches(context.Text).Select(m => m.Value.Trim())
            .Concat(WordPhone().Matches(context.Normalized).Select(m => m.Value.Trim()))
            .ToList();
        if (matches.Count > 0) context.Flag("Chứa số điện thoại (vi phạm quy định chống lách luật BR-01)", matches);
    }
}

internal sealed partial class EmailRule : ScreeningRule
{
    public override int Order => 20;

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+\s*(?:@|\(at\)|\[at\])\s*[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.IgnoreCase)]
    private static partial Regex Email();

    protected override void Inspect(ScreeningContext context)
    {
        var matches = Email().Matches(context.Text).Select(m => m.Value).ToList();
        if (matches.Count > 0) context.Flag("Chứa địa chỉ email", matches);
    }
}

internal sealed partial class SocialLinkRule : ScreeningRule
{
    public override int Order => 30;

    [GeneratedRegex(@"(?:https?://\S+|www\.\S+|\b(?:facebook|fb|zalo|m\.me|messenger|telegram|t\.me|instagram|tiktok)(?:\.com|\.me|\.vn)?(?:/\S*)?)", RegexOptions.IgnoreCase)]
    private static partial Regex Link();

    protected override void Inspect(ScreeningContext context)
    {
        var matches = Link().Matches(context.Text).Select(m => m.Value).ToList();
        if (matches.Count > 0) context.Flag("Chứa liên kết / tài khoản mạng xã hội", matches);
    }
}

internal sealed class BadWordRule : ScreeningRule
{
    // Danh sách tối thiểu để minh hoạ; Phase 4 chuyển sang bảng cấu hình do admin quản lý.
    private static readonly string[] Words = ["lừa đảo", "đồ ngu", "vcl", "đm", "dm", "cút", "khốn nạn"];

    public override int Order => 40;

    protected override void Inspect(ScreeningContext context)
    {
        var matches = Words
            .Where(w => Regex.IsMatch(context.Normalized, $@"(?<![\p{{L}}\d]){Regex.Escape(w)}(?![\p{{L}}\d])"))
            .ToList();
        if (matches.Count > 0) context.Flag("Chứa từ ngữ không phù hợp", matches);
    }
}

/// <summary>Lắp các luật (đăng ký qua DI) thành chuỗi theo Order và chạy; kèm che nội dung & phân tích sắc thái.</summary>
internal sealed class ContentScreeningService(IEnumerable<ScreeningRule> rules, ISentimentAnalyzer? sentiment = null) : IModerationModuleApi
{
    private readonly ScreeningRule? _head = BuildChain(rules);

    public string Mask(string text, IReadOnlyList<string> matches) =>
        matches.Where(m => !string.IsNullOrWhiteSpace(m))
            .OrderByDescending(m => m.Length)
            .Aggregate(text, (current, m) => current.Replace(m, "***", StringComparison.OrdinalIgnoreCase));

    public Task<SentimentResult> AnalyzeReviewAsync(string? content, int stars, CancellationToken cancellationToken = default) =>
        (sentiment ?? new RuleBasedSentimentAnalyzer()).AnalyzeAsync(content, stars, cancellationToken);

    public ScreeningResult Screen(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || _head is null) return ScreeningResult.Clean;

        var context = new ScreeningContext(text);
        _head.Handle(context);
        return context.Reasons.Count == 0
            ? ScreeningResult.Clean
            : new ScreeningResult(true, context.Reasons, context.Matches);
    }

    private static ScreeningRule? BuildChain(IEnumerable<ScreeningRule> rules)
    {
        var ordered = rules.OrderBy(r => r.Order).ToList();
        for (var i = 0; i < ordered.Count - 1; i++) ordered[i].SetNext(ordered[i + 1]);
        return ordered.FirstOrDefault();
    }
}
