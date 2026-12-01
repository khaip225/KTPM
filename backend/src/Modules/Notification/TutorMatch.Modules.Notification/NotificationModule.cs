using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Notification.Contracts;
using TutorMatch.Modules.Notification.Infrastructure;

namespace TutorMatch.Modules.Notification;

/// <summary>
/// Module Notification — Thông báo in-app (lưu DB + SignalR realtime), email, thông báo hàng loạt (FR-NOTI).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class NotificationModule : IModule
{
    public const string ModuleName = "Notification";
    public const string SchemaName = "notification";
    public const string HubPath = "/hubs/notifications";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplicationFromAssembly(typeof(NotificationModule).Assembly);
        services.AddModuleDbContext<NotificationDbContext>(configuration, SchemaName);

        // Strategy: các kênh gửi; Factory chọn kênh theo loại thông báo.
        services.AddScoped<INotificationChannel, InAppChannel>();
        services.AddScoped<INotificationChannel, EmailChannel>();
        services.AddScoped<NotificationChannelFactory>();
        services.AddScoped<NotificationDispatcher>();

        services.AddScoped<INotificationModuleApi>(sp => sp.GetRequiredService<NotificationDispatcher>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => endpoints.MapHub<NotificationHub>(HubPath);

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<NotificationDbContext>(cancellationToken);
}
