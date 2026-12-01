using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.BackgroundJobs;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Billing.Application;
using TutorMatch.Modules.Billing.Contracts;
using TutorMatch.Modules.Billing.Infrastructure;
using TutorMatch.Modules.Billing.Infrastructure.Features;

namespace TutorMatch.Modules.Billing;

/// <summary>
/// Module Billing — Học phí theo kỳ, xác nhận 2 phía, hoa hồng trung tâm, nhắc hạn (UC08, FR-PAY, FR-COM).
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
        services.AddApplicationFromAssembly(typeof(BillingModule).Assembly);
        services.AddModuleDbContext<BillingDbContext>(configuration, SchemaName);

        services.AddSingleton(configuration.GetSection(BillingOptions.SectionName).Get<BillingOptions>() ?? new BillingOptions());

        // Strategy: chính sách hoa hồng, chọn theo cấu hình Billing:CommissionPolicy.
        services.AddSingleton<ICommissionPolicy, FirstMonthPercentagePolicy>();
        services.AddSingleton<ICommissionPolicy, TieredPolicy>();
        services.AddSingleton<CommissionPolicyResolver>();

        services.AddScoped<BillingNames>();
        services.AddScoped<TuitionGenerator>();

        // Job định kỳ: sinh kỳ học phí, nhắc hạn học phí/hoa hồng
        services.AddRecurringJob<TuitionGenerationJob>();
        services.AddRecurringJob<BillingReminderJob>();

        services.AddScoped<IBillingModuleApi, BillingModuleApi>();
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<BillingDbContext>(cancellationToken);
}
