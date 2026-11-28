using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Matching;

/// <summary>
/// Module Matching — Bài đăng tìm gia sư, ứng tuyển, đặt gia sư trực tiếp, auto-ranking (FR-MATCH, FR-POST, BR-02).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class MatchingModule : IModule
{
    public const string ModuleName = "Matching";
    public const string SchemaName = "matching";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(MatchingModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<MatchingDbContext>(configuration, SchemaName);
        // services.AddScoped<IMatchingModuleApi, MatchingModuleApi>();
    }
}
