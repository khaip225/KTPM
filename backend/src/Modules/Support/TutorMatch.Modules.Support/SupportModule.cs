using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Support.Contracts;
using TutorMatch.Modules.Support.Infrastructure;

namespace TutorMatch.Modules.Support;

/// <summary>
/// Module Support — "Hộp thư cứu cánh": ticket hỗ trợ, trao đổi kèm tệp, ưu tiên & trạng thái (UC12, FR-TICKET).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class SupportModule : IModule
{
    public const string ModuleName = "Support";
    public const string SchemaName = "support";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplicationFromAssembly(typeof(SupportModule).Assembly);
        services.AddModuleDbContext<SupportDbContext>(configuration, SchemaName);
        services.AddScoped<TicketMapper>();
        services.AddScoped<ISupportModuleApi, SupportModuleApi>();
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<SupportDbContext>(cancellationToken);
}
