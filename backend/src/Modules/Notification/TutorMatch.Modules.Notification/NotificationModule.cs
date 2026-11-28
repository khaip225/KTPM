using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Notification;

/// <summary>
/// Module Notification — Thông báo in-app/email/push, chiến dịch broadcast (FR-NOTI).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class NotificationModule : IModule
{
    public const string ModuleName = "Notification";
    public const string SchemaName = "notification";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(NotificationModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<NotificationDbContext>(configuration, SchemaName);
        // services.AddScoped<INotificationModuleApi, NotificationModuleApi>();
    }
}
