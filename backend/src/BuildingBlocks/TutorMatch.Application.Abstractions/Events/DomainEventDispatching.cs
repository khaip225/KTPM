using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.SharedKernel.Events;

namespace TutorMatch.Application.Abstractions.Events;

/// <summary>
/// Observer pattern: mỗi handler "lắng nghe" một loại domain event.
/// Ví dụ: ClassActivatedEvent → Billing tạo Commission, Chat mở khóa số điện thoại.
/// </summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task Handle(TEvent domainEvent, CancellationToken cancellationToken);
}

public interface IDomainEventDispatcher
{
    Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);
}

internal sealed class DomainEventDispatcher(IServiceProvider serviceProvider) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, EventHandlerWrapper> Wrappers = new();

    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        foreach (var domainEvent in domainEvents)
        {
            var wrapper = Wrappers.GetOrAdd(
                domainEvent.GetType(),
                static eventType => (EventHandlerWrapper)Activator.CreateInstance(
                    typeof(EventHandlerWrapperImpl<>).MakeGenericType(eventType))!);

            await wrapper.Handle(domainEvent, serviceProvider, cancellationToken);
        }
    }

    private abstract class EventHandlerWrapper
    {
        public abstract Task Handle(IDomainEvent domainEvent, IServiceProvider serviceProvider, CancellationToken ct);
    }

    private sealed class EventHandlerWrapperImpl<TEvent> : EventHandlerWrapper
        where TEvent : IDomainEvent
    {
        public override async Task Handle(IDomainEvent domainEvent, IServiceProvider serviceProvider, CancellationToken ct)
        {
            foreach (var handler in serviceProvider.GetServices<IDomainEventHandler<TEvent>>())
            {
                await handler.Handle((TEvent)domainEvent, ct);
            }
        }
    }
}
