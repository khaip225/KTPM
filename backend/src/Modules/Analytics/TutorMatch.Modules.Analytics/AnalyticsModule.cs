using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Analytics.Application;
using TutorMatch.Modules.Analytics.Contracts;
using TutorMatch.Modules.Analytics.Infrastructure;

namespace TutorMatch.Modules.Analytics;

/// <summary>
/// Module Analytics — Nhật ký hệ thống, dashboard admin & gia sư, gợi ý vận hành (rule-based + Gemini) (UC13, FR-DASH).
/// Chỉ ĐỌC số liệu qua contract các module khác (Facade SnapshotBuilder). Đây là type public DUY NHẤT của module.
/// </summary>
public sealed class AnalyticsModule : IModule
{
    public const string ModuleName = "Analytics";
    public const string SchemaName = "analytics";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplicationFromAssembly(typeof(AnalyticsModule).Assembly);
        services.AddModuleDbContext<AnalyticsDbContext>(configuration, SchemaName);

        // Adapter cho port IAuditTrail — AuditBehavior của pipeline ghi mọi Command thành công vào system_logs.
        services.AddScoped<IAuditTrail, AuditTrail>();
        services.AddScoped<SnapshotBuilder>();

        // Strategy: các luật gợi ý vận hành
        services.AddSingleton<IInsightRule, SupplyDemandRule>();
        services.AddSingleton<IInsightRule, PeakHourRule>();
        services.AddSingleton<IInsightRule, MatchRateRule>();
        services.AddSingleton<IInsightRule, CommissionRule>();
        services.AddSingleton<IInsightRule, QualityRule>();

        services.AddScoped<IAnalyticsModuleApi, AnalyticsModuleApi>();
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<AnalyticsDbContext>(cancellationToken);
}
