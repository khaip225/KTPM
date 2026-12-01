using Microsoft.Extensions.Logging;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.BackgroundJobs;
using TutorMatch.Modules.Classroom.Application;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Classroom.Domain;

namespace TutorMatch.Modules.Classroom.Infrastructure;

/// <summary>
/// FR-SCHEDULE-02: mỗi 5 phút tìm buổi học sắp diễn ra (trước 1 ngày / trước 30 phút) chưa nhắc,
/// đánh dấu đã nhắc rồi phát SessionReminderDue — module Notification (Phase 3) gửi thông báo cho cả 2 bên.
/// Template Method: chỉ hiện thực các bước, khung chạy do RecurringJobBase quản lý.
/// </summary>
internal sealed class SessionReminderJob(
    IClassRepository classes,
    IClassroomUnitOfWork unitOfWork,
    IEventBus eventBus,
    IDateTimeProvider clock,
    ILogger<SessionReminderJob> logger) : RecurringJobBase<TutorClass>(logger)
{
    private readonly List<SessionReminderDueIntegrationEvent> _pending = [];

    public override string JobId => "classroom.session-reminders";

    public override string Cron => "*/5 * * * *";

    protected override Task<IReadOnlyList<TutorClass>> LoadBatchAsync(CancellationToken cancellationToken) =>
        classes.GetWithDueRemindersAsync(clock.UtcNow, cancellationToken);

    protected override Task<bool> ProcessAsync(TutorClass tutorClass, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var changed = false;

        foreach (var session in tutorClass.Sessions.Where(s => s.Status == SessionStatus.Upcoming && s.StartTime > now))
        {
            // Sắp tới trong 30 phút → chỉ gửi nhắc 30 phút (bỏ qua nhắc 1 ngày đã quá muộn).
            if (session.StartTime <= now.AddMinutes(30) && session.Reminder30MinSentAt is null)
            {
                session.MarkReminded(oneDay: false, now);
                session.MarkReminded(oneDay: true, session.Reminder1DaySentAt ?? now);
                Queue(tutorClass, session, ReminderTypes.ThirtyMinutes);
                changed = true;
            }
            else if (session.StartTime <= now.AddDays(1) && session.Reminder1DaySentAt is null)
            {
                session.MarkReminded(oneDay: true, now);
                Queue(tutorClass, session, ReminderTypes.OneDay);
                changed = true;
            }
        }

        return Task.FromResult(changed);
    }

    protected override Task CommitAsync(CancellationToken cancellationToken) => unitOfWork.SaveChangesAsync(cancellationToken);

    /// <summary>Chỉ phát event SAU KHI đã lưu cờ "đã nhắc" — tránh nhắc trùng nếu lưu thất bại.</summary>
    protected override async Task AfterCommitAsync(CancellationToken cancellationToken)
    {
        foreach (var reminder in _pending)
            await eventBus.PublishAsync(reminder, cancellationToken);
        _pending.Clear();
    }

    private void Queue(TutorClass c, ClassSession s, string type) =>
        _pending.Add(new SessionReminderDueIntegrationEvent(s.Id, c.Id, c.TutorUserId, c.StudentUserId, s.StartTime, type));
}
