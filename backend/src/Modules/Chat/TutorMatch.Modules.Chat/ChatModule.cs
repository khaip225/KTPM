using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Chat.Contracts;
using TutorMatch.Modules.Chat.Infrastructure;
using TutorMatch.Modules.Chat.Infrastructure.Features;

namespace TutorMatch.Modules.Chat;

/// <summary>
/// Module Chat — Nhắn tin 1-1 realtime (SignalR), gửi ảnh/tệp, trạng thái đã xem & online (UC10, FR-CHAT, BR-01).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class ChatModule : IModule
{
    public const string ModuleName = "Chat";
    public const string SchemaName = "chat";
    public const string HubPath = "/hubs/chat";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplicationFromAssembly(typeof(ChatModule).Assembly);
        services.AddModuleDbContext<ChatDbContext>(configuration, SchemaName);
        services.AddScoped<ChatService>();

        services.AddSingleton<PresenceTracker>();
        services.AddSingleton<IChatModuleApi>(sp => sp.GetRequiredService<PresenceTracker>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => endpoints.MapHub<ChatHub>(HubPath);

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<ChatDbContext>(cancellationToken);
}
