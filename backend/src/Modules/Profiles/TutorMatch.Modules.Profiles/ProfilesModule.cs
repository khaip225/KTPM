using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Profiles.Application;
using TutorMatch.Modules.Profiles.Application.Events;
using TutorMatch.Modules.Profiles.Application.Me;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.Modules.Profiles.Infrastructure;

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
        services.AddApplicationFromAssembly(typeof(ProfilesModule).Assembly);

        services.AddModuleDbContext<ProfilesDbContext>(configuration, SchemaName);
        services.AddScoped<IProfilesUnitOfWork>(sp => sp.GetRequiredService<ProfilesDbContext>());
        services.AddScoped<IUserProfileRepository, UserProfileRepository>();
        services.AddScoped<ITutorProfileRepository, TutorProfileRepository>();
        services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
        services.AddScoped<IAdminProfileRepository, AdminProfileRepository>();
        services.AddScoped<IKycDocumentRepository, KycDocumentRepository>();
        services.AddScoped<IProfilesReadService, ProfilesReadService>();
        services.AddScoped<ProfileProvisioner>();
        services.AddScoped<SubjectValidator>();
        services.AddScoped<ProfilesSeeder>();

        // Contract công khai cho module khác
        services.AddScoped<IProfilesModuleApi, ProfilesModuleApi>();
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<ProfilesDbContext>(cancellationToken);

    public Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<ProfilesSeeder>().SeedAsync(cancellationToken);
}
