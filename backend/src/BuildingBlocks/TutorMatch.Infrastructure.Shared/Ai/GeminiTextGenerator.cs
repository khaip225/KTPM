using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TutorMatch.Application.Abstractions.Services;

namespace TutorMatch.Infrastructure.Shared.Ai;

public sealed class GeminiOptions
{
    public const string SectionName = "Ai:Gemini";

    /// <summary>Đặt bằng user-secrets: dotnet user-secrets set "Ai:Gemini:ApiKey" "...". Để trống = tắt AI.</summary>
    public string ApiKey { get; init; } = string.Empty;

    /// <summary>Đổi được bằng cấu hình Ai:Gemini:Model nếu Google ngừng hỗ trợ model mặc định.</summary>
    public string Model { get; init; } = "gemini-2.5-flash";

    public int TimeoutSeconds { get; init; } = 15;
}

/// <summary>Adapter gọi Google Gemini REST API (generateContent). Lỗi mạng/quota → trả null, không làm hỏng nghiệp vụ.</summary>
internal sealed class GeminiTextGenerator(HttpClient http, IOptions<GeminiOptions> options, ILogger<GeminiTextGenerator> logger)
    : IAiTextGenerator
{
    public bool IsEnabled => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    public async Task<string?> GenerateAsync(string prompt, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled) return null;

        try
        {
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{options.Value.Model}:generateContent";
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(new { contents = new[] { new { parts = new[] { new { text = prompt } } } } }),
            };
            request.Headers.Add("x-goog-api-key", options.Value.ApiKey);

            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Gemini trả về {Status}", (int)response.StatusCode);
                return null;
            }

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            return json.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0]
                .GetProperty("text").GetString();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or IndexOutOfRangeException)
        {
            logger.LogWarning(ex, "Gọi Gemini thất bại — dùng thuật toán dự phòng");
            return null;
        }
    }
}

public static class AiExtensions
{
    public static IServiceCollection AddAiTextGenerator(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(GeminiOptions.SectionName);
        services.Configure<GeminiOptions>(section);
        services.AddHttpClient<IAiTextGenerator, GeminiTextGenerator>(client =>
            client.Timeout = TimeSpan.FromSeconds(section.GetValue("TimeoutSeconds", 15)));
        return services;
    }
}
