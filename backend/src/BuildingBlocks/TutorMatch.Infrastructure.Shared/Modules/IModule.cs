using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TutorMatch.Infrastructure.Shared.Modules;

/// <summary>
/// Điểm vào (entry point) của một module trong Modular Monolith.
/// Host (TutorMatch.Api) chỉ biết interface này — mọi thứ bên trong module đều internal.
/// </summary>
public interface IModule
{
    /// <summary>Tên module, vd. "Matching".</summary>
    string Name { get; }

    /// <summary>Schema SQL Server riêng của module, vd. "matching".</summary>
    string Schema { get; }

    /// <summary>Đăng ký service của module vào DI container (DbContext, repository, handler...).</summary>
    void Register(IServiceCollection services, IConfiguration configuration);

    /// <summary>Map endpoint đặc biệt (SignalR hub...). Controller được nạp tự động, không cần map ở đây.</summary>
    void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }

    /// <summary>Bước 1 khi khởi động: áp dụng migration cho schema của module.</summary>
    Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Bước 2 (sau khi MỌI module đã migrate): tạo dữ liệu mẫu — có thể phát event sang module khác.</summary>
    Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;
}
