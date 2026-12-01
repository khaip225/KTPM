using FluentValidation;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Classroom.Domain;
using TutorMatch.SharedKernel.Paging;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Classroom.Application;

// =====================================================================
// UC06.3 / UC06.4 — Danh sách & chi tiết lớp; FR-SCHEDULE-04 lịch tổng hợp
// =====================================================================
internal sealed record GetMyClassesQuery : IQuery<IReadOnlyList<ClassSummaryDto>>;

internal sealed class GetMyClassesHandler(ICurrentUser currentUser, IClassroomReadService reads)
    : IQueryHandler<GetMyClassesQuery, IReadOnlyList<ClassSummaryDto>>
{
    public async Task<Result<IReadOnlyList<ClassSummaryDto>>> Handle(GetMyClassesQuery query, CancellationToken cancellationToken) =>
        Result.Success(await reads.GetClassesForUserAsync(currentUser.UserId!.Value, cancellationToken));
}

internal sealed record GetClassDetailQuery(long ClassId) : IQuery<ClassDetailDto>;

internal sealed class GetClassDetailHandler(ICurrentUser currentUser, IClassroomReadService reads)
    : IQueryHandler<GetClassDetailQuery, ClassDetailDto>
{
    public async Task<Result<ClassDetailDto>> Handle(GetClassDetailQuery query, CancellationToken cancellationToken)
    {
        var detail = await reads.GetClassDetailAsync(query.ClassId, cancellationToken);
        if (detail is null) return ClassErrors.ClassNotFound;

        var userId = currentUser.UserId!.Value;
        var isParticipant = detail.Class.Tutor.Id == userId || detail.Class.Student.Id == userId;
        return isParticipant || currentUser.IsInRole(Roles.Admin) ? detail : ClassErrors.NotParticipant;
    }
}

internal sealed record GetMyScheduleQuery(DateTime? From, DateTime? To) : IQuery<IReadOnlyList<ScheduleItemDto>>;

internal sealed class GetMyScheduleHandler(ICurrentUser currentUser, IClassroomReadService reads, IDateTimeProvider clock)
    : IQueryHandler<GetMyScheduleQuery, IReadOnlyList<ScheduleItemDto>>
{
    public async Task<Result<IReadOnlyList<ScheduleItemDto>>> Handle(GetMyScheduleQuery q, CancellationToken cancellationToken)
    {
        var from = q.From?.ToUniversalTime() ?? clock.UtcNow.Date.AddDays(-7);
        var to = q.To?.ToUniversalTime() ?? from.AddDays(42);
        if (to <= from || to - from > TimeSpan.FromDays(120))
            return Error.Validation("Schedule.Range", "Khoảng thời gian không hợp lệ (tối đa 120 ngày).");

        return Result.Success(await reads.GetScheduleAsync(currentUser.UserId!.Value, from, to, cancellationToken));
    }
}

internal sealed record GetClassesForAdminQuery(string? Status, int Page, int PageSize) : IQuery<PagedResult<ClassSummaryDto>>;

internal sealed class GetClassesForAdminHandler(IClassroomReadService reads) : IQueryHandler<GetClassesForAdminQuery, PagedResult<ClassSummaryDto>>
{
    public async Task<Result<PagedResult<ClassSummaryDto>>> Handle(GetClassesForAdminQuery q, CancellationToken cancellationToken) =>
        Result.Success(await reads.GetClassesForAdminAsync(q.Status, new PageRequest(q.Page, q.PageSize), cancellationToken));
}

// =====================================================================
// FR-TRIAL-03 — Học viên xác nhận học chính thức / không tiếp tục sau học thử
// UC06.5 / UC06.6 — Kết thúc / huỷ lớp
// =====================================================================
internal enum ClassAction
{
    Confirm,
    DeclineTrial,
    Cancel,
    Complete,
}

internal sealed record ChangeClassStatusCommand(long ClassId, ClassAction Action, string? Reason) : ICommand<ClassDetailDto>;

internal sealed class ChangeClassStatusValidator : AbstractValidator<ChangeClassStatusCommand>
{
    public ChangeClassStatusValidator()
    {
        RuleFor(c => c.Reason).NotEmpty().When(c => c.Action == ClassAction.Cancel).WithMessage("Nhập lý do huỷ lớp.");
        RuleFor(c => c.Reason).MaximumLength(500);
    }
}

internal sealed class ChangeClassStatusHandler(
    ICurrentUser currentUser, IClassRepository classes, IDateTimeProvider clock, IClassroomUnitOfWork unitOfWork, IClassroomReadService reads)
    : ICommandHandler<ChangeClassStatusCommand, ClassDetailDto>
{
    public async Task<Result<ClassDetailDto>> Handle(ChangeClassStatusCommand c, CancellationToken cancellationToken)
    {
        var tutorClass = await classes.GetByIdAsync(c.ClassId, cancellationToken);
        if (tutorClass is null) return ClassErrors.ClassNotFound;

        var userId = currentUser.UserId!.Value;
        var now = clock.UtcNow;
        var result = c.Action switch
        {
            ClassAction.Confirm => tutorClass.Confirm(userId, now),
            ClassAction.DeclineTrial => tutorClass.DeclineTrial(userId, c.Reason, now),
            ClassAction.Cancel => tutorClass.Cancel(userId, c.Reason!, now),
            ClassAction.Complete => tutorClass.Complete(userId, now),
            _ => throw new ArgumentOutOfRangeException(nameof(c)),
        };
        if (result.IsFailure) return result.Error;

        // SaveChanges → domain event (ClassActivated / ClassCancelled) → integration event cho Billing/Matching.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reads.GetClassDetailAsync(tutorClass.Id, cancellationToken))!;
    }
}

// =====================================================================
// FR-SCHEDULE-01/03 — Xếp lịch, đổi lịch, huỷ buổi, học bù, hoàn thành buổi
// =====================================================================
internal sealed record AddSessionsCommand(long ClassId, IReadOnlyList<SlotInput>? Slots, WeeklyPattern? Weekly, string? Note)
    : ICommand<ClassDetailDto>;

internal sealed class AddSessionsValidator : AbstractValidator<AddSessionsCommand>
{
    public AddSessionsValidator()
    {
        RuleFor(c => c).Must(c => (c.Slots is { Count: > 0 }) ^ (c.Weekly is not null))
            .WithName("schedule").WithMessage("Gửi danh sách buổi học (slots) HOẶC lịch lặp hằng tuần (weekly).");
        RuleFor(c => c.Slots!.Count).LessThanOrEqualTo(ScheduleFactory.MaxSessionsPerRequest).When(c => c.Slots is not null);
        RuleFor(c => c.Note).MaximumLength(500);
        When(c => c.Weekly is not null, () =>
        {
            RuleFor(c => c.Weekly!.Days).NotEmpty().WithMessage("Chọn ít nhất một ngày trong tuần.");
            RuleFor(c => c.Weekly!.Weeks).InclusiveBetween(1, 26).WithMessage("Số tuần từ 1 đến 26.");
            RuleFor(c => c.Weekly!.DurationMinutes).InclusiveBetween(30, 240).WithMessage("Mỗi buổi từ 30 đến 240 phút.");
            RuleFor(c => c.Weekly!.StartTime).Matches(@"^\d{1,2}:\d{2}(:\d{2})?$").WithMessage("Giờ bắt đầu dạng HH:mm.");
            RuleFor(c => c.Weekly!.Days.Count * c.Weekly!.Weeks).LessThanOrEqualTo(ScheduleFactory.MaxSessionsPerRequest)
                .WithName("weekly").WithMessage($"Tối đa {ScheduleFactory.MaxSessionsPerRequest} buổi mỗi lần tạo.");
        });
    }
}

internal sealed class AddSessionsHandler(
    ICurrentUser currentUser, IClassRepository classes, IDateTimeProvider clock, IClassroomUnitOfWork unitOfWork,
    IClassroomReadService reads, IEventBus eventBus)
    : ICommandHandler<AddSessionsCommand, ClassDetailDto>
{
    public async Task<Result<ClassDetailDto>> Handle(AddSessionsCommand c, CancellationToken cancellationToken)
    {
        var tutorClass = await classes.GetByIdAsync(c.ClassId, cancellationToken);
        if (tutorClass is null) return ClassErrors.ClassNotFound;

        var slots = c.Weekly is not null ? ScheduleFactory.Weekly(c.Weekly) : ScheduleFactory.FromSlots(c.Slots!);

        // Quy tắc xuyên nhiều aggregate (các lớp khác của gia sư) → kiểm tra ở tầng Application.
        if (await classes.TutorHasConflictAsync(tutorClass.TutorUserId, slots, tutorClass.Id, cancellationToken))
            return ClassErrors.TutorBusy;

        var added = tutorClass.AddSessions(currentUser.UserId!.Value, slots, c.Note, clock.UtcNow);
        if (added.IsFailure) return added.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await eventBus.PublishAsync(new SessionChangedIntegrationEvent(
            tutorClass.Id, tutorClass.TutorUserId, tutorClass.StudentUserId, tutorClass.TutorUserId,
            SessionChangeTypes.Added, slots[0].Start), cancellationToken);
        return (await reads.GetClassDetailAsync(tutorClass.Id, cancellationToken))!;
    }
}

internal enum SessionAction
{
    Reschedule,
    Cancel,
    Makeup,
    Complete,
}

internal sealed record ChangeSessionCommand(long ClassId, long SessionId, SessionAction Action, SlotInput? Slot, string? Reason)
    : ICommand<ClassDetailDto>;

internal sealed class ChangeSessionValidator : AbstractValidator<ChangeSessionCommand>
{
    public ChangeSessionValidator()
    {
        RuleFor(c => c.Slot).NotNull().When(c => c.Action is SessionAction.Reschedule or SessionAction.Makeup)
            .WithMessage("Chọn thời gian mới.");
        RuleFor(c => c.Reason).NotEmpty().When(c => c.Action == SessionAction.Cancel).WithMessage("Nhập lý do nghỉ học.");
    }
}

internal sealed class ChangeSessionHandler(
    ICurrentUser currentUser, IClassRepository classes, IDateTimeProvider clock, IClassroomUnitOfWork unitOfWork,
    IClassroomReadService reads, IEventBus eventBus)
    : ICommandHandler<ChangeSessionCommand, ClassDetailDto>
{
    public async Task<Result<ClassDetailDto>> Handle(ChangeSessionCommand c, CancellationToken cancellationToken)
    {
        var tutorClass = await classes.GetByIdAsync(c.ClassId, cancellationToken);
        if (tutorClass is null) return ClassErrors.ClassNotFound;

        var userId = currentUser.UserId!.Value;
        var now = clock.UtcNow;
        var slot = c.Slot is null ? default : ScheduleFactory.FromSlots([c.Slot])[0];

        if (c.Action is SessionAction.Reschedule or SessionAction.Makeup
            && await classes.TutorHasConflictAsync(tutorClass.TutorUserId, [slot], tutorClass.Id, cancellationToken))
            return ClassErrors.TutorBusy;

        var result = c.Action switch
        {
            SessionAction.Reschedule => tutorClass.Reschedule(userId, c.SessionId, slot, now),
            SessionAction.Cancel => tutorClass.CancelSession(userId, c.SessionId, c.Reason!, now),
            SessionAction.Makeup => tutorClass.AddMakeupSession(userId, c.SessionId, slot, now),
            SessionAction.Complete => tutorClass.CompleteSession(userId, c.SessionId, now),
            _ => throw new ArgumentOutOfRangeException(nameof(c)),
        };
        if (result.IsFailure) return result.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // FR-NOTI-04: nghỉ học / dời lịch / học bù → báo cho bên còn lại.
        var changeType = c.Action switch
        {
            SessionAction.Cancel => SessionChangeTypes.Cancelled,
            SessionAction.Reschedule => SessionChangeTypes.Rescheduled,
            SessionAction.Makeup => SessionChangeTypes.Makeup,
            _ => null,
        };
        if (changeType is not null)
        {
            var when = c.Slot is null
                ? tutorClass.Sessions.First(s => s.Id == c.SessionId).StartTime
                : slot.Start;
            await eventBus.PublishAsync(new SessionChangedIntegrationEvent(
                tutorClass.Id, tutorClass.TutorUserId, tutorClass.StudentUserId, userId, changeType, when), cancellationToken);
        }
        return (await reads.GetClassDetailAsync(tutorClass.Id, cancellationToken))!;
    }
}
