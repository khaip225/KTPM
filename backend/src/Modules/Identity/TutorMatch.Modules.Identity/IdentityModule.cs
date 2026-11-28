using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Identity;

/// <summary>
/// Module Identity — Đăng ký, OTP, đăng nhập, JWT/refresh token, phân quyền (FR-AUTH-01..04).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class IdentityModule : IModule
{
    public const string ModuleName = "Identity";
    public const string SchemaName = "identity";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(IdentityModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<IdentityDbContext>(configuration, SchemaName);
        // services.AddScoped<IIdentityModuleApi, IdentityModuleApi>();
    }
}
