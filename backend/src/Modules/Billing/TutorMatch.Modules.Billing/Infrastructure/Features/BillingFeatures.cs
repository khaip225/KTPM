using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.BackgroundJobs;
using TutorMatch.Modules.Billing.Application;
using TutorMatch.Modules.Billing.Contracts;
using TutorMatch.Modules.Billing.Domain;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Billing.Infrastructure.Features;

internal static class VnTime
{
    public static DateOnly Today(DateTime utcNow) => DateOnly.FromDateTime(utcNow.AddHours(7));

    public static DateTime StartOfDayUtc(DateOnly day) => day.ToDateTime(TimeOnly.MinValue).AddHours(-7);
}

// =============================== Event handlers ===============================

/// <summary>
/// FR-TRIAL-04 / FR-COM-01: lớp chính thức → (1) bật thu học phí cho lớp, (2) tạo hoa hồng tháng đầu theo Strategy.
/// Idempotent theo ClassId.
/// </summary>
internal sealed class ClassActivatedHandler(
    BillingDbContext db,
    IClassroomModuleApi classroom,
    CommissionPolicyResolver policies,
    BillingOptions options,
    IDateTimeProvider clock,
    IEventBus eventBus,
    ILogger<ClassActivatedHandler> logger) : IIntegrationEventHandler<ClassActivatedIntegrationEvent>
{
    public async Task Handle(ClassActivatedIntegrationEvent e, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        if (!await db.ClassBillings.AnyAsync(b => b.ClassId == e.ClassId, cancellationToken))
            db.ClassBillings.Add(ClassBilling.Start(e.ClassId, e.TutorUserId, e.StudentUserId, e.SubjectId, e.TuitionFee, now));

        if (await db.Commissions.AnyAsync(c => c.ClassId == e.ClassId, cancellationToken))
        {
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        // Doanh thu tháng đầu = học phí/buổi × số buổi đã xếp trong 30 ngày đầu (chưa xếp → số buổi mặc định).
        var sessions = await classroom.CountSessionsAsync(e.ClassId, now.AddDays(-1), now.AddDays(30), cancellationToken);
        if (sessions == 0) sessions = options.DefaultSessionsPerMonth;

        var policy = policies.Current;
        var quote = policy.Quote(e.TuitionFee, sessions);
        var commission = Commission.Create(e.ClassId, e.TutorUserId, e.StudentUserId, quote.BaseAmount, quote.Rate, quote.PolicyName,
            VnTime.Today(now).AddDays(options.CommissionDueDays), now);
        db.Commissions.Add(commission);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Tạo hoa hồng #{Id} cho lớp #{ClassId}: {Amount} ({Policy})", commission.Id, e.ClassId, commission.Amount, policy.Name);
        await eventBus.PublishAsync(new CommissionCreatedIntegrationEvent(commission.Id, e.TutorUserId, commission.Amount, commission.DueDate),
            cancellationToken);
    }
}

internal sealed class ClassCancelledHandler(BillingDbContext db) : IIntegrationEventHandler<ClassCancelledIntegrationEvent>
{
    public async Task Handle(ClassCancelledIntegrationEvent e, CancellationToken cancellationToken)
    {
        var billing = await db.ClassBillings.FirstOrDefaultAsync(b => b.ClassId == e.ClassId, cancellationToken);
        if (billing is null) return;
        billing.Stop();
        await db.SaveChangesAsync(cancellationToken);
    }
}

// =============================== DTO & tra cứu ===============================
internal sealed record ClassBillingDto(
    long ClassId, long TutorUserId, string TutorName, long StudentUserId, string StudentName, string SubjectName,
    decimal FeePerSession, int? BillingDay, bool IsActive);

internal sealed record PaymentDto(
    long Id, long ClassId, string Period, int Sessions, decimal Amount, DateOnly DueDate, string Status,
    DateTime? StudentConfirmedAt, DateTime? PaidAt, string? Note, string TutorName, string StudentName, string SubjectName);

internal sealed record CommissionDto(
    long Id, long ClassId, long TutorUserId, string TutorName, string StudentName, decimal BaseAmount, decimal Rate, decimal Amount,
    DateOnly DueDate, string Status, DateTime? PaidAt, string PolicyName, DateTime CreatedAt);

internal sealed record MyBillingDto(
    IReadOnlyList<ClassBillingDto> Classes,
    IReadOnlyList<PaymentDto> Payments,
    IReadOnlyList<CommissionDto> Commissions,
    TutorIncomeStats? Income);

internal sealed class BillingNames(IProfilesModuleApi profiles, ICatalogModuleApi catalog)
{
    public async Task<(IReadOnlyDictionary<long, UserSummary> Users, IReadOnlyDictionary<long, string> Subjects)> LoadAsync(
        IEnumerable<long> userIds, IEnumerable<long> subjectIds, CancellationToken ct)
    {
        var users = await profiles.GetUsersAsync(userIds.Distinct().ToList(), ct);
        var subjects = (await catalog.GetSubjectsAsync(subjectIds.Distinct().ToList(), ct)).ToDictionary(s => s.Id, s => s.Name);
        return (users, subjects);
    }

    public static string Name(IReadOnlyDictionary<long, UserSummary> users, long id) =>
        users.TryGetValue(id, out var u) ? u.FullName : $"#{id}";
}

internal sealed record GetMyBillingQuery : IQuery<MyBillingDto>;

internal sealed class GetMyBillingHandler(
    BillingDbContext db, ICurrentUser currentUser, BillingNames names, IBillingModuleApi api, IDateTimeProvider clock)
    : IQueryHandler<GetMyBillingQuery, MyBillingDto>
{
    public async Task<Result<MyBillingDto>> Handle(GetMyBillingQuery q, CancellationToken cancellationToken)
    {
        var me = currentUser.UserId!.Value;
        var isTutor = currentUser.IsInRole(Roles.Tutor);

        var classes = await db.ClassBillings.AsNoTracking()
            .Where(b => isTutor ? b.TutorUserId == me : b.StudentUserId == me)
            .OrderByDescending(b => b.CreatedAt).ToListAsync(cancellationToken);
        var payments = await db.Payments.AsNoTracking()
            .Where(p => isTutor ? p.TutorUserId == me : p.StudentUserId == me)
            .OrderByDescending(p => p.DueDate).Take(200).ToListAsync(cancellationToken);
        var commissions = isTutor
            ? await db.Commissions.AsNoTracking().Where(c => c.TutorUserId == me).OrderByDescending(c => c.CreatedAt).ToListAsync(cancellationToken)
            : [];

        var subjectByClass = classes.ToDictionary(c => c.ClassId, c => c.SubjectId);
        var (users, subjects) = await names.LoadAsync(
            classes.SelectMany(c => new[] { c.TutorUserId, c.StudentUserId })
                .Concat(payments.SelectMany(p => new[] { p.TutorUserId, p.StudentUserId }))
                .Concat(commissions.SelectMany(c => new[] { c.TutorUserId, c.StudentUserId })),
            classes.Select(c => c.SubjectId), cancellationToken);

        string SubjectOf(long classId) =>
            subjectByClass.TryGetValue(classId, out var sid) && subjects.TryGetValue(sid, out var n) ? n : "";

        return new MyBillingDto(
            classes.Select(c => new ClassBillingDto(c.ClassId, c.TutorUserId, BillingNames.Name(users, c.TutorUserId), c.StudentUserId,
                BillingNames.Name(users, c.StudentUserId), SubjectOf(c.ClassId), c.FeePerSession, c.BillingDay, c.IsActive)).ToList(),
            payments.Select(p => ToDto(p, users, SubjectOf(p.ClassId))).ToList(),
            commissions.Select(c => ToDto(c, users)).ToList(),
            isTutor ? await api.GetTutorIncomeAsync(me, clock.UtcNow, cancellationToken) : null);
    }

    public static PaymentDto ToDto(TuitionPayment p, IReadOnlyDictionary<long, UserSummary> users, string subject) => new(
        p.Id, p.ClassId, p.Period, p.Sessions, p.Amount, p.DueDate, p.Status.ToString(), p.StudentConfirmedAt, p.PaidAt, p.Note,
        BillingNames.Name(users, p.TutorUserId), BillingNames.Name(users, p.StudentUserId), subject);

    public static CommissionDto ToDto(Commission c, IReadOnlyDictionary<long, UserSummary> users) => new(
        c.Id, c.ClassId, c.TutorUserId, BillingNames.Name(users, c.TutorUserId), BillingNames.Name(users, c.StudentUserId),
        c.BaseAmount, c.Rate, c.Amount, c.DueDate, c.Status.ToString(), c.PaidAt, c.PolicyName, c.CreatedAt);
}

// =============================== Gia sư: chọn ngày thu, lập kỳ học phí ===============================
internal sealed record SetBillingDayCommand(long ClassId, int Day) : ICommand;

internal sealed class SetBillingDayHandler(BillingDbContext db, ICurrentUser currentUser) : ICommandHandler<SetBillingDayCommand>
{
    public async Task<Result> Handle(SetBillingDayCommand c, CancellationToken cancellationToken)
    {
        var billing = await db.ClassBillings.FirstOrDefaultAsync(b => b.ClassId == c.ClassId, cancellationToken);
        if (billing is null) return BillingErrors.ClassNotActive;
        if (billing.TutorUserId != currentUser.UserId) return BillingErrors.NotYourClass;

        var result = billing.SetBillingDay(c.Day);
        if (result.IsSuccess) await db.SaveChangesAsync(cancellationToken);
        return result;
    }
}

internal sealed record CreatePaymentCommand(long ClassId, int? Sessions, string? Note) : ICommand<PaymentDto>;

internal sealed class CreatePaymentValidator : AbstractValidator<CreatePaymentCommand>
{
    public CreatePaymentValidator()
    {
        RuleFor(c => c.Sessions).InclusiveBetween(1, 60).When(c => c.Sessions is not null).WithMessage("Số buổi từ 1 đến 60.");
        RuleFor(c => c.Note).MaximumLength(500);
    }
}

/// <summary>Lập kỳ học phí tháng hiện tại ngay (không chờ job) — gia sư nhập số buổi hoặc để hệ thống đếm.</summary>
internal sealed class CreatePaymentHandler(
    BillingDbContext db, ICurrentUser currentUser, TuitionGenerator generator, BillingNames names, IDateTimeProvider clock)
    : ICommandHandler<CreatePaymentCommand, PaymentDto>
{
    public async Task<Result<PaymentDto>> Handle(CreatePaymentCommand c, CancellationToken cancellationToken)
    {
        var billing = await db.ClassBillings.FirstOrDefaultAsync(b => b.ClassId == c.ClassId, cancellationToken);
        if (billing is null || !billing.IsActive) return BillingErrors.ClassNotActive;
        if (billing.TutorUserId != currentUser.UserId) return BillingErrors.NotYourClass;

        var created = await generator.GenerateAsync(billing, VnTime.Today(clock.UtcNow), c.Sessions, c.Note, cancellationToken);
        if (created.IsFailure) return created.Error;
        await db.SaveChangesAsync(cancellationToken);
        await generator.PublishPendingAsync(cancellationToken);

        var (users, subjects) = await names.LoadAsync([billing.TutorUserId, billing.StudentUserId], [billing.SubjectId], cancellationToken);
        return GetMyBillingHandler.ToDto(created.Value, users, subjects.GetValueOrDefault(billing.SubjectId) ?? "");
    }
}

/// <summary>Sinh kỳ học phí cho một lớp (dùng chung cho job hằng ngày và thao tác tay của gia sư).</summary>
internal sealed class TuitionGenerator(BillingDbContext db, IClassroomModuleApi classroom, BillingOptions options, IDateTimeProvider clock, IEventBus eventBus)
{
    private readonly List<TuitionPayment> _created = [];

    public async Task<Result<TuitionPayment>> GenerateAsync(
        ClassBilling billing, DateOnly today, int? sessions, string? note, CancellationToken ct)
    {
        var period = today.ToString("yyyy-MM");
        if (await db.Payments.AnyAsync(p => p.ClassId == billing.ClassId && p.Period == period, ct))
            return Error.Conflict("Billing.PeriodExists", $"Đã có kỳ học phí tháng {today:MM/yyyy} cho lớp này.");

        // Số buổi: do gia sư nhập, hoặc đếm buổi học (không tính buổi huỷ) trong 30 ngày trước ngày thu.
        var count = sessions ?? await classroom.CountSessionsAsync(
            billing.ClassId, VnTime.StartOfDayUtc(today.AddDays(-30)), VnTime.StartOfDayUtc(today.AddDays(1)), ct);
        if (count == 0) count = options.DefaultSessionsPerMonth;

        var payment = TuitionPayment.Create(billing.ClassId, billing.TutorUserId, billing.StudentUserId, period, count,
            billing.FeePerSession * count, today.AddDays(options.TuitionDueDays), note, clock.UtcNow);
        db.Payments.Add(payment);
        _created.Add(payment);
        return payment;
    }

    public async Task PublishPendingAsync(CancellationToken ct)
    {
        // Gọi SAU khi đã lưu: Id kỳ học phí đã có — báo học viên có kỳ học phí mới.
        foreach (var p in _created)
            await eventBus.PublishAsync(new TuitionReminderIntegrationEvent(
                p.Id, p.ClassId, p.StudentUserId, p.TutorUserId, p.Amount, p.DueDate, ReminderStages.BeforeDue), ct);
        _created.Clear();
    }
}

// =============================== Xác nhận thanh toán học phí ===============================
internal sealed record ConfirmPaymentCommand(long PaymentId) : ICommand;

internal sealed class ConfirmPaymentHandler(BillingDbContext db, ICurrentUser currentUser, IDateTimeProvider clock, IEventBus eventBus)
    : ICommandHandler<ConfirmPaymentCommand>
{
    public async Task<Result> Handle(ConfirmPaymentCommand c, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.FirstOrDefaultAsync(p => p.Id == c.PaymentId, cancellationToken);
        if (payment is null) return BillingErrors.NotFound;

        var me = currentUser.UserId!.Value;
        bool byTutor;
        Result result;
        if (payment.TutorUserId == me)
        {
            byTutor = true;
            result = payment.ConfirmByTutor(clock.UtcNow);
        }
        else if (payment.StudentUserId == me)
        {
            byTutor = false;
            result = payment.ConfirmByStudent(clock.UtcNow);
        }
        else
        {
            return BillingErrors.NotYourClass;
        }

        if (result.IsFailure) return result;
        await db.SaveChangesAsync(cancellationToken);
        await eventBus.PublishAsync(
            new TuitionConfirmedIntegrationEvent(payment.Id, payment.StudentUserId, payment.TutorUserId, payment.Amount, byTutor), cancellationToken);
        return Result.Success();
    }
}

// =============================== Admin: hoa hồng & doanh thu ===============================
internal sealed record GetCommissionsQuery(string? Status) : IQuery<IReadOnlyList<CommissionDto>>;

internal sealed class GetCommissionsHandler(BillingDbContext db, BillingNames names) : IQueryHandler<GetCommissionsQuery, IReadOnlyList<CommissionDto>>
{
    public async Task<Result<IReadOnlyList<CommissionDto>>> Handle(GetCommissionsQuery q, CancellationToken cancellationToken)
    {
        var query = db.Commissions.AsNoTracking();
        if (Enum.TryParse<CommissionStatus>(q.Status, true, out var status)) query = query.Where(c => c.Status == status);
        var items = await query.OrderBy(c => c.Status).ThenBy(c => c.DueDate).Take(500).ToListAsync(cancellationToken);

        var (users, _) = await names.LoadAsync(items.SelectMany(c => new[] { c.TutorUserId, c.StudentUserId }), [], cancellationToken);
        IReadOnlyList<CommissionDto> result = items.Select(c => GetMyBillingHandler.ToDto(c, users)).ToList();
        return Result.Success(result);
    }
}

internal sealed record MarkCommissionPaidCommand(long CommissionId) : ICommand;

internal sealed class MarkCommissionPaidHandler(BillingDbContext db, ICurrentUser currentUser, IDateTimeProvider clock, IEventBus eventBus)
    : ICommandHandler<MarkCommissionPaidCommand>
{
    public async Task<Result> Handle(MarkCommissionPaidCommand c, CancellationToken cancellationToken)
    {
        var commission = await db.Commissions.FirstOrDefaultAsync(x => x.Id == c.CommissionId, cancellationToken);
        if (commission is null) return BillingErrors.NotFound;

        var result = commission.MarkPaid(currentUser.UserId!.Value, clock.UtcNow);
        if (result.IsFailure) return result;
        await db.SaveChangesAsync(cancellationToken);
        await eventBus.PublishAsync(new CommissionPaidIntegrationEvent(commission.Id, commission.TutorUserId, commission.Amount), cancellationToken);
        return Result.Success();
    }
}

internal sealed record GetRevenueQuery : IQuery<RevenueStats>;

internal sealed class GetRevenueHandler(IBillingModuleApi api) : IQueryHandler<GetRevenueQuery, RevenueStats>
{
    public async Task<Result<RevenueStats>> Handle(GetRevenueQuery q, CancellationToken cancellationToken) =>
        await api.GetRevenueStatsAsync(cancellationToken);
}

// =============================== Jobs ===============================

/// <summary>Hằng ngày: đến ngày thu của lớp → sinh kỳ học phí tháng (FR-PAY-01).</summary>
internal sealed class TuitionGenerationJob(BillingDbContext db, TuitionGenerator generator, IDateTimeProvider clock, ILogger<TuitionGenerationJob> logger)
    : RecurringJobBase<ClassBilling>(logger)
{
    public override string JobId => "billing.generate-tuition";

    public override string Cron => "0 1 * * *";

    protected override async Task<IReadOnlyList<ClassBilling>> LoadBatchAsync(CancellationToken cancellationToken)
    {
        var day = VnTime.Today(clock.UtcNow).Day;
        return await db.ClassBillings.Where(b => b.IsActive && b.BillingDay != null && b.BillingDay <= day).ToListAsync(cancellationToken);
    }

    protected override async Task<bool> ProcessAsync(ClassBilling billing, CancellationToken cancellationToken) =>
        (await generator.GenerateAsync(billing, VnTime.Today(clock.UtcNow), null, null, cancellationToken)).IsSuccess;

    protected override Task CommitAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    protected override Task AfterCommitAsync(CancellationToken cancellationToken) => generator.PublishPendingAsync(cancellationToken);
}

/// <summary>Mỗi giờ: nhắc học phí & hoa hồng trước hạn 3 ngày / đúng hạn / quá hạn (FR-PAY-02, FR-COM-03), đánh dấu quá hạn.</summary>
internal sealed class BillingReminderJob(BillingDbContext db, IDateTimeProvider clock, IEventBus eventBus, ILogger<BillingReminderJob> logger)
    : RecurringJobBase<object>(logger)
{
    private readonly List<IIntegrationEvent> _pending = [];

    public override string JobId => "billing.reminders";

    public override string Cron => "0 * * * *";

    protected override async Task<IReadOnlyList<object>> LoadBatchAsync(CancellationToken cancellationToken)
    {
        var horizon = VnTime.Today(clock.UtcNow).AddDays(3);
        var payments = await db.Payments
            .Where(p => (p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Overdue) && p.DueDate <= horizon)
            .ToListAsync(cancellationToken);
        var commissions = await db.Commissions.Where(c => c.Status != CommissionStatus.Paid && c.DueDate <= horizon).ToListAsync(cancellationToken);
        return [.. payments, .. commissions];
    }

    protected override Task<bool> ProcessAsync(object item, CancellationToken cancellationToken)
    {
        var today = VnTime.Today(clock.UtcNow);
        switch (item)
        {
            case TuitionPayment p when p.NextReminder(today) is { } stage:
                _pending.Add(new TuitionReminderIntegrationEvent(p.Id, p.ClassId, p.StudentUserId, p.TutorUserId, p.Amount, p.DueDate, stage));
                return Task.FromResult(true);
            case Commission c when c.NextReminder(today) is { } stage:
                _pending.Add(new CommissionReminderIntegrationEvent(c.Id, c.TutorUserId, c.Amount, c.DueDate, stage));
                return Task.FromResult(true);
            default:
                return Task.FromResult(false);
        }
    }

    protected override Task CommitAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    protected override async Task AfterCommitAsync(CancellationToken cancellationToken)
    {
        foreach (var e in _pending) await eventBus.PublishAsync(e, cancellationToken);
        _pending.Clear();
    }
}
