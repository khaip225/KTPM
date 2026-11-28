using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Billing;

/// <summary>
/// Module Billing — Học phí, hoa hồng, ví và giao dịch ví (FR-PAY, FR-COM).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class BillingModule : IModule
{
    public const string ModuleName = "Billing";
    public const string SchemaName = "billing";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(BillingModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<BillingDbContext>(configuration, SchemaName);
        // services.AddScoped<IBillingModuleApi, BillingModuleApi>();
    }
}
