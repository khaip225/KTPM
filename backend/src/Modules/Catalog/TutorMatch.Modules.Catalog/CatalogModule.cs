using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Catalog;

/// <summary>
/// Module Catalog — Danh mục môn học, môn học, cấp học, môn gia sư dạy (FR-SUBJECT).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class CatalogModule : IModule
{
    public const string ModuleName = "Catalog";
    public const string SchemaName = "catalog";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(CatalogModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<CatalogDbContext>(configuration, SchemaName);
        // services.AddScoped<ICatalogModuleApi, CatalogModuleApi>();
    }
}
