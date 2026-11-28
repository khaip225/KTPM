using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace TutorMatch.Application.Abstractions.Events;

/// <summary>
/// Integration Event: sự kiện một module CÔNG BỐ cho module khác (khai báo trong project *.Contracts).
/// Khác Domain Event (nội bộ module): đây là "hợp đồng" giao tiếp giữa các bounded context —
/// ví dụ Identity công bố AccountRegistered, Profiles lắng nghe để tạo hồ sơ người dùng.
/// </summary>
public interface IIntegrationEvent
{
    Guid Id { get; }

    DateTime OccurredOnUtc { get; }
}

public abstract record IntegrationEvent : IIntegrationEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public DateTime OccurredOnUtc { get; init; } = DateTime.UtcNow;
}

public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task Handle(TEvent integrationEvent, CancellationToken cancellationToken);
}

/// <summary>
/// Event Bus (Publish/Subscribe): module phát sự kiện mà không cần biết ai lắng nghe.
/// Hiện tại chạy in-process; muốn tách microservice chỉ cần thay hiện thực bằng RabbitMQ.
/// </summary>
public interface IEventBus
{
    Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent;
}

internal sealed class InMemoryEventBus(IServiceProvider serviceProvider) : IEventBus
{
    private static readonly ConcurrentDictionary<Type, Func<IServiceProvider, IIntegrationEvent, CancellationToken, Task>> Dispatchers = new();

    public Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        // Dùng kiểu runtime để handler của kiểu cụ thể luôn được gọi, kể cả khi publish qua biến kiểu cha.
        var dispatcher = Dispatchers.GetOrAdd(integrationEvent.GetType(), static eventType =>
        {
            var method = typeof(InMemoryEventBus)
                .GetMethod(nameof(DispatchTyped), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .MakeGenericMethod(eventType);
            return (sp, evt, ct) => (Task)method.Invoke(null, [sp, evt, ct])!;
        });

        return dispatcher(serviceProvider, integrationEvent, cancellationToken);
    }

    private static async Task DispatchTyped<TEvent>(IServiceProvider serviceProvider, IIntegrationEvent integrationEvent, CancellationToken ct)
        where TEvent : IIntegrationEvent
    {
        foreach (var handler in serviceProvider.GetServices<IIntegrationEventHandler<TEvent>>())
        {
            await handler.Handle((TEvent)integrationEvent, ct);
        }
    }
}
