using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TutorMatch.Application.Abstractions.Behaviors;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Messaging;

namespace TutorMatch.Application.Abstractions;

public static class DependencyInjection
{
    /// <summary>
    /// Đăng ký Mediator + pipeline. Thứ tự đăng ký behavior = thứ tự thực thi (ngoài → trong):
    /// Logging → Validation → (Transaction, thêm ở Phase 1) → Handler.
    /// </summary>
    public static IServiceCollection AddMessaging(this IServiceCollection services)
    {
        services.TryAddScoped<ISender, Sender>();
        services.TryAddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.TryAddScoped<IEventBus, InMemoryEventBus>();

        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuditBehavior<,>));

        return services;
    }

    /// <summary>
    /// Mỗi module gọi hàm này với assembly của mình: tự quét và đăng ký
    /// request handler, domain/integration event handler và FluentValidation validator (kể cả class internal).
    /// </summary>
    public static IServiceCollection AddApplicationFromAssembly(this IServiceCollection services, Assembly assembly)
    {
        var openHandlerTypes = new[]
        {
            typeof(IRequestHandler<,>), typeof(IDomainEventHandler<>), typeof(IIntegrationEventHandler<>),
        };

        var registrations =
            from type in assembly.GetTypes()
            where type is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false }
            from serviceType in type.GetInterfaces()
            where serviceType.IsGenericType && openHandlerTypes.Contains(serviceType.GetGenericTypeDefinition())
            select (serviceType, type);

        foreach (var (serviceType, implementationType) in registrations)
        {
            services.TryAddEnumerable(ServiceDescriptor.Scoped(serviceType, implementationType));
        }

        services.AddValidatorsFromAssembly(assembly, ServiceLifetime.Scoped, includeInternalTypes: true);

        return services;
    }
}
