using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace TutorMatch.Infrastructure.Shared.Security;

/// <summary>Cấu hình JWT (section "Jwt"). SigningKey thật phải đặt bằng user-secrets / biến môi trường.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = "TutorMatch";

    public string Audience { get; init; } = "TutorMatch.Clients";

    public string SigningKey { get; init; } = string.Empty;

    public int AccessTokenMinutes { get; init; } = 30;

    public int RefreshTokenDays { get; init; } = 7;

    public SymmetricSecurityKey GetSecurityKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}

/// <summary>Tên claim dùng trong access token (giữ ngắn gọn, chuẩn JWT).</summary>
public static class TutorMatchClaims
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string Email = "email";
}

public static class JwtAuthenticationExtensions
{
    /// <summary>
    /// Xác thực JWT dùng chung cho mọi module (cross-cutting concern) — module Identity phát token,
    /// các module khác chỉ cần [Authorize]. Hỗ trợ token qua query "access_token" cho SignalR (Phase 3).
    /// </summary>
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(JwtOptions.SectionName);
        services.Configure<JwtOptions>(section);

        var options = section.Get<JwtOptions>() ?? new JwtOptions();
        if (Encoding.UTF8.GetByteCount(options.SigningKey) < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey chưa cấu hình hoặc ngắn hơn 32 byte. " +
                "Đặt bằng: dotnet user-secrets set \"Jwt:SigningKey\" \"<chuỗi ngẫu nhiên dài>\"");
        }

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = options.Issuer,
                    ValidateAudience = true,
                    ValidAudience = options.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = options.GetSecurityKey(),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = TutorMatchClaims.Subject,
                    RoleClaimType = TutorMatchClaims.Role,
                };
                jwt.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorization();
        return services;
    }
}
