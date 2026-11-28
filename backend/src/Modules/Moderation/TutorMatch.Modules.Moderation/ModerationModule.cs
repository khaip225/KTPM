using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Moderation;

/// <summary>
/// Module Moderation — Kiểm duyệt nội dung tự động + duyệt tay (FR-MOD).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class ModerationModule : IModule
{
    public const string ModuleName = "Moderation";
    public const string SchemaName = "moderation";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(ModerationModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<ModerationDbContext>(configuration, SchemaName);
        // services.AddScoped<IModerationModuleApi, ModerationModuleApi>();
    }
}
