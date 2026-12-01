using Microsoft.Extensions.Logging;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Classroom.Domain;
using TutorMatch.Modules.Matching.Contracts;

namespace TutorMatch.Modules.Classroom.Application;

/// <summary>
/// Lắng nghe Matching: ghép cặp thành công → mở lớp học (TRIAL nếu học thử — FR-TRIAL-02).
/// Idempotent theo (nguồn, id nguồn): event có phát lại cũng không tạo trùng lớp.
/// </summary>
internal sealed class MatchConfirmedHandler(
    IClassRepository classes, IDateTimeProvider clock, IClassroomUnitOfWork unitOfWork, IEventBus eventBus, ILogger<MatchConfirmedHandler> logger)
    : IIntegrationEventHandler<MatchConfirmedIntegrationEvent>
{
    public async Task Handle(MatchConfirmedIntegrationEvent e, CancellationToken cancellationToken)
    {
        if (await classes.ExistsForSourceAsync(e.SourceType, e.SourceId, cancellationToken)) return;

        var tutorClass = TutorClass.Open(
            e.SourceType, e.SourceId, e.TutorUserId, e.StudentUserId, e.SubjectId, e.TuitionFee,
            e.TeachingMode, e.Address, e.ScheduleNote, e.WantsTrial, clock.UtcNow);

        classes.Add(tutorClass);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await eventBus.PublishAsync(
            new ClassOpenedIntegrationEvent(tutorClass.Id, tutorClass.TutorUserId, tutorClass.StudentUserId, e.WantsTrial), cancellationToken);
        logger.LogInformation("Mở lớp #{ClassId} ({Status}) từ {Source} #{SourceId}", tutorClass.Id, tutorClass.Status, e.SourceType, e.SourceId);
    }
}

/// <summary>Domain event → Integration event: lớp ACTIVE (Billing tạo hoa hồng ở Phase 3 — FR-TRIAL-04).</summary>
internal sealed class ClassActivatedHandler(IEventBus eventBus) : IDomainEventHandler<ClassActivatedDomainEvent>
{
    public Task Handle(ClassActivatedDomainEvent e, CancellationToken cancellationToken)
    {
        var c = e.Class;
        return eventBus.PublishAsync(
            new ClassActivatedIntegrationEvent(c.Id, c.TutorUserId, c.StudentUserId, c.SubjectId, c.TuitionFee), cancellationToken);
    }
}

/// <summary>Domain event → Integration event: lớp bị huỷ (Matching mở lại bài đăng — FR-MATCH-04).</summary>
internal sealed class ClassCancelledHandler(IEventBus eventBus) : IDomainEventHandler<ClassCancelledDomainEvent>
{
    public Task Handle(ClassCancelledDomainEvent e, CancellationToken cancellationToken)
    {
        var c = e.Class;
        return eventBus.PublishAsync(new ClassCancelledIntegrationEvent(
            c.Id, c.SourceType, c.SourceId, c.TutorUserId, c.StudentUserId, e.WasActive,
            c.CancelledByUserId ?? 0, c.CancelReason ?? string.Empty), cancellationToken);
    }
}
