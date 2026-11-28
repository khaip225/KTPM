using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Chat;

/// <summary>
/// Module Chat — Chat realtime, tin nhắn ảnh/file, seen/online, chặn SĐT (FR-CHAT, BR-01).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class ChatModule : IModule
{
    public const string ModuleName = "Chat";
    public const string SchemaName = "chat";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(ChatModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<ChatDbContext>(configuration, SchemaName);
        // services.AddScoped<IChatModuleApi, ChatModuleApi>();
    }
}
