using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Support;

/// <summary>
/// Module Support — Ticket hỗ trợ/khiếu nại và luồng trao đổi (FR-TICKET).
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
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(SupportModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<SupportDbContext>(configuration, SchemaName);
        // services.AddScoped<ISupportModuleApi, SupportModuleApi>();
    }
}
