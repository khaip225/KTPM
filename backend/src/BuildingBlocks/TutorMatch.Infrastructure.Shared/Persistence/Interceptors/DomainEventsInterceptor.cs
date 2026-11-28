using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.SharedKernel.Events;

namespace TutorMatch.Infrastructure.Shared.Persistence.Interceptors;

/// <summary>
/// Gom domain event từ các Aggregate trước khi lưu, và phát (dispatch) SAU KHI lưu thành công —
/// handler chỉ phản ứng với thay đổi đã thực sự được commit.
/// (Phase 3 sẽ nâng cấp thành Outbox để không mất event khi handler lỗi.)
/// </summary>
public sealed class DomainEventsInterceptor(IDomainEventDispatcher dispatcher) : SaveChangesInterceptor
{
    private readonly List<IDomainEvent> _pending = [];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        PublishAsync(CancellationToken.None).GetAwaiter().GetResult();
        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await PublishAsync(cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        _pending.Clear();
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending.Clear();
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void Collect(DbContext? context)
    {
        if (context is null) return;

        foreach (var entry in context.ChangeTracker.Entries<IHasDomainEvents>())
        {
            var aggregate = entry.Entity;
            if (aggregate.DomainEvents.Count == 0) continue;

            _pending.AddRange(aggregate.DomainEvents);
            aggregate.ClearDomainEvents();
        }
    }

    private async Task PublishAsync(CancellationToken cancellationToken)
    {
        if (_pending.Count == 0) return;

        var events = _pending.ToArray();
        _pending.Clear();
        await dispatcher.DispatchAsync(events, cancellationToken);
    }
}
