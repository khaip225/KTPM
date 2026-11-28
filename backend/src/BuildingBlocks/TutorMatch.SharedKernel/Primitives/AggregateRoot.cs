using TutorMatch.SharedKernel.Events;

namespace TutorMatch.SharedKernel.Primitives;

/// <summary>
/// Aggregate Root: điểm truy cập duy nhất vào một cụm entity; là nơi phát sinh Domain Event
/// (Observer pattern) — ví dụ StudentPost.Accept() raise PostMatchedEvent.
/// Repository chỉ làm việc với Aggregate Root.
/// </summary>
public abstract class AggregateRoot<TId> : Entity<TId>, IHasDomainEvents
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot()
    {
    }

    protected AggregateRoot(TId id) : base(id)
    {
    }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}

public abstract class AggregateRoot : AggregateRoot<long>
{
    protected AggregateRoot()
    {
    }

    protected AggregateRoot(long id) : base(id)
    {
    }
}
