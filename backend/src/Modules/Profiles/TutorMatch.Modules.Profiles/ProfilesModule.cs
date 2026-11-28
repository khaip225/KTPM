using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Profiles;

/// <summary>
/// Module Profiles — Hồ sơ người dùng, hồ sơ gia sư/học viên/admin, KYC (FR-PROFILE, FR-KYC).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class ProfilesModule : IModule
{
    public const string ModuleName = "Profiles";
    public const string SchemaName = "profile";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(ProfilesModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<ProfilesDbContext>(configuration, SchemaName);
        // services.AddScoped<IProfilesModuleApi, ProfilesModuleApi>();
    }
}
