using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Moderation.Application;
using TutorMatch.Modules.Moderation.Contracts;
using TutorMatch.Modules.Moderation.Infrastructure;

namespace TutorMatch.Modules.Moderation;

/// <summary>
/// Module Moderation — Kiểm duyệt nội dung tự động (chuỗi luật + phân tích sắc thái) và hàng đợi duyệt tay (FR-MOD).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class ModerationModule : IModule
{
    public const string ModuleName = "Moderation";
    public const string SchemaName = "moderation";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplicationFromAssembly(typeof(ModerationModule).Assembly);
        services.AddModuleDbContext<ModerationDbContext>(configuration, SchemaName);

        // Chain of Responsibility — thêm luật mới chỉ cần đăng ký thêm ở đây.
        services.AddSingleton<ScreeningRule, PhoneNumberRule>();
        services.AddSingleton<ScreeningRule, EmailRule>();
        services.AddSingleton<ScreeningRule, SocialLinkRule>();
        services.AddSingleton<ScreeningRule, BadWordRule>();

        // Strategy phân tích sắc thái: Gemini (nếu có key) → dự phòng luật từ điển.
        services.AddSingleton<RuleBasedSentimentAnalyzer>();
        services.AddScoped<ISentimentAnalyzer, AiSentimentAnalyzer>();

        // Contract công khai cho module khác
        services.AddScoped<IModerationModuleApi, ContentScreeningService>();
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<ModerationDbContext>(cancellationToken);
}
