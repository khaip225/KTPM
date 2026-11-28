using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TutorMatch.Infrastructure.Shared.Modules;

public static class ModuleExtensions
{
    /// <summary>Gọi Register() của từng module — Composition Root.</summary>
    public static IServiceCollection AddModules(
        this IServiceCollection services, IConfiguration configuration, IReadOnlyList<IModule> modules)
    {
        foreach (var module in modules)
        {
            module.Register(services, configuration);
        }

        services.AddSingleton(modules);
        return services;
    }

    /// <summary>
    /// Nạp controller nằm trong assembly của các module (kể cả controller <c>internal</c>,
    /// để module không lộ type public nào ngoài lớp IModule).
    /// </summary>
    public static IMvcBuilder AddModuleControllers(this IMvcBuilder builder, IEnumerable<IModule> modules)
    {
        builder.ConfigureApplicationPartManager(manager =>
        {
            foreach (var assembly in modules.Select(m => m.GetType().Assembly).Distinct())
            {
                if (manager.ApplicationParts.OfType<AssemblyPart>().All(p => p.Assembly != assembly))
                {
                    manager.ApplicationParts.Add(new AssemblyPart(assembly));
                }
            }

            var defaultProviders = manager.FeatureProviders.OfType<ControllerFeatureProvider>().ToList();
            foreach (var provider in defaultProviders)
            {
                manager.FeatureProviders.Remove(provider);
            }

            manager.FeatureProviders.Add(new InternalControllerFeatureProvider());
        });

        return builder;
    }

    public static IEndpointRouteBuilder MapModuleEndpoints(this IEndpointRouteBuilder endpoints, IEnumerable<IModule> modules)
    {
        foreach (var module in modules)
        {
            module.MapEndpoints(endpoints);
        }

        return endpoints;
    }

    /// <summary>
    /// Khởi tạo dữ liệu khi app khởi động: migrate TẤT CẢ module trước, sau đó mới seed
    /// (seed của module này có thể phát event mà module khác xử lý → bảng của module kia phải có sẵn).
    /// </summary>
    public static async Task InitializeModulesAsync(
        this IServiceProvider services, IEnumerable<IModule> modules, bool seed, CancellationToken cancellationToken = default)
    {
        var moduleList = modules.ToList();

        await using (var scope = services.CreateAsyncScope())
        {
            foreach (var module in moduleList)
                await module.MigrateAsync(scope.ServiceProvider, cancellationToken);
        }

        if (!seed) return;

        foreach (var module in moduleList)
        {
            await using var scope = services.CreateAsyncScope();
            await module.SeedAsync(scope.ServiceProvider, cancellationToken);
        }
    }

    /// <summary>Giống ControllerFeatureProvider mặc định nhưng chấp nhận cả class internal.</summary>
    private sealed class InternalControllerFeatureProvider : ControllerFeatureProvider
    {
        protected override bool IsController(TypeInfo typeInfo) =>
            typeInfo is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false }
            && !typeInfo.IsDefined(typeof(NonControllerAttribute))
            && (typeInfo.Name.EndsWith("Controller", StringComparison.OrdinalIgnoreCase)
                || typeInfo.IsDefined(typeof(ControllerAttribute)));
    }
}
