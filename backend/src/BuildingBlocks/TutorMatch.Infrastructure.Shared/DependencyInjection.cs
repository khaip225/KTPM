using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Ai;
using TutorMatch.Infrastructure.Shared.BackgroundJobs;
using TutorMatch.Infrastructure.Shared.Health;
using TutorMatch.Infrastructure.Shared.Persistence.Interceptors;
using TutorMatch.Infrastructure.Shared.Security;
using TutorMatch.Infrastructure.Shared.Storage;
using TutorMatch.Infrastructure.Shared.Services;

namespace TutorMatch.Infrastructure.Shared;

public static class DependencyInjection
{
    public const string ReadyTag = "ready";

    /// <summary>Đăng ký hạ tầng dùng chung cho mọi module. Gọi 1 lần ở Program.cs.</summary>
    public static IServiceCollection AddSharedInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMessaging();

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<IRequestContext, HttpRequestContext>();

        // SignalR (Chat, Notification realtime) — định danh người nhận bằng claim "sub" của JWT.
        services.AddSignalR();
        services.AddSingleton<Microsoft.AspNetCore.SignalR.IUserIdProvider, SubClaimUserIdProvider>();

        // Interceptor scoped: mỗi request/DbContext có danh sách domain event chờ phát riêng.
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<DomainEventsInterceptor>();

        services.AddJwtAuthentication(configuration);
        services.AddFileStorage(configuration);
        services.AddBackgroundJobs(configuration);
        services.AddAiTextGenerator(configuration);

        services.AddHealthChecks()
            .AddCheck<SqlServerHealthCheck>("sqlserver", tags: [ReadyTag]);

        return services;
    }
}
