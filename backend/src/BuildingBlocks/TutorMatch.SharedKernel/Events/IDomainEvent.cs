namespace TutorMatch.SharedKernel.Events;

/// <summary>Sự kiện nghiệp vụ đã xảy ra trong domain (thì quá khứ: PostMatched, ClassActivated...).</summary>
public interface IDomainEvent
{
    Guid EventId { get; }

    DateTime OccurredOnUtc { get; }
}

public abstract record DomainEvent : IDomainEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();

    public DateTime OccurredOnUtc { get; init; } = DateTime.UtcNow;
}

/// <summary>Đối tượng giữ danh sách domain event chờ phát (Aggregate Root).</summary>
public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
