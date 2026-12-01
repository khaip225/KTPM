namespace TutorMatch.Application.Abstractions.Services;

/// <summary>
/// Port gọi mô hình ngôn ngữ (Gemini). Adapter pattern: nghiệp vụ chỉ biết interface này; không cấu hình API key
/// thì <see cref="IsEnabled"/> = false và các module tự dùng thuật toán luật (rule-based) thay thế.
/// </summary>
public interface IAiTextGenerator
{
    bool IsEnabled { get; }

    /// <summary>Trả về văn bản sinh ra, hoặc null nếu lỗi / chưa bật.</summary>
    Task<string?> GenerateAsync(string prompt, CancellationToken cancellationToken = default);
}
