using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Identity.Application;
using TutorMatch.Modules.Identity.Application.Auth;
using TutorMatch.Modules.Identity.Contracts;
using TutorMatch.Modules.Identity.Infrastructure;

namespace TutorMatch.Modules.Identity;

/// <summary>
/// Module Identity — Đăng ký, OTP, đăng nhập, JWT/refresh token, phân quyền (FR-AUTH-01..04).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class IdentityModule : IModule
{
    public const string ModuleName = "Identity";
    public const string SchemaName = "identity";
    public const string AuthRateLimitPolicy = "auth";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplicationFromAssembly(typeof(IdentityModule).Assembly);

        services.AddModuleDbContext<IdentityDbContext>(configuration, SchemaName);
        services.AddScoped<IIdentityUnitOfWork>(sp => sp.GetRequiredService<IdentityDbContext>());
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<IOtpCodeRepository, OtpCodeRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddScoped<OtpIssuer>();
        services.AddScoped<AuthSessionFactory>();
        services.AddScoped<IdentitySeeder>();

        // Strategy + Factory: chọn kênh gửi OTP theo cấu hình Otp:Channel.
        services.Configure<OtpOptions>(configuration.GetSection(OtpOptions.SectionName));
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.AddSingleton<ConsoleOtpSender>();
        services.AddSingleton<EmailOtpSender>();
        services.AddSingleton<IOtpSender>(sp =>
            string.Equals(sp.GetRequiredService<IOptions<OtpOptions>>().Value.Channel, "Email", StringComparison.OrdinalIgnoreCase)
                ? sp.GetRequiredService<EmailOtpSender>()
                : sp.GetRequiredService<ConsoleOtpSender>());

        // Contract công khai cho module khác
        services.AddScoped<IIdentityModuleApi, IdentityModuleApi>();

        // Chống brute-force: tối đa 20 request/phút/IP cho nhóm endpoint /auth.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = configuration.GetValue("RateLimiting:AuthPerMinute", 20),
                    Window = TimeSpan.FromMinutes(1),
                }));
        });
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<IdentityDbContext>(cancellationToken);

    public Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IdentitySeeder>().SeedAsync(cancellationToken);
}
