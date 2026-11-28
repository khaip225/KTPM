using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Analytics;

/// <summary>
/// Module Analytics — Dashboard gia sư/admin, AI insights, system logs (FR-DASH).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class AnalyticsModule : IModule
{
    public const string ModuleName = "Analytics";
    public const string SchemaName = "analytics";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(AnalyticsModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<AnalyticsDbContext>(configuration, SchemaName);
        // services.AddScoped<IAnalyticsModuleApi, AnalyticsModuleApi>();
    }
}
