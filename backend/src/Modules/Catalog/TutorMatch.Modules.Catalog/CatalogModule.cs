using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Catalog.Application;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Catalog.Infrastructure;

namespace TutorMatch.Modules.Catalog;

/// <summary>
/// Module Catalog — Danh mục môn học, môn học, cấp học (FR-SUBJECT).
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
        services.AddApplicationFromAssembly(typeof(CatalogModule).Assembly);

        services.AddModuleDbContext<CatalogDbContext>(configuration, SchemaName);
        services.AddScoped<ICatalogUnitOfWork>(sp => sp.GetRequiredService<CatalogDbContext>());
        services.AddScoped<ISubjectCategoryRepository, SubjectCategoryRepository>();
        services.AddScoped<ISubjectRepository, SubjectRepository>();
        services.AddScoped<ICatalogReadService, CatalogReadService>();
        services.AddScoped<CatalogSeeder>();

        // Contract công khai cho module khác
        services.AddScoped<ICatalogModuleApi, CatalogModuleApi>();
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<CatalogDbContext>(cancellationToken);

    public Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<CatalogSeeder>().SeedAsync(cancellationToken);
}
