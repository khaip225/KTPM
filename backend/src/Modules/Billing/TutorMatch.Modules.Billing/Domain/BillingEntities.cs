using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Billing.Domain;

internal enum PaymentStatus
{
    Pending,
    StudentConfirmed,
    Paid,
    Overdue,
}

internal enum CommissionStatus
{
    Pending,
    Paid,
    Overdue,
}

internal static class BillingErrors
{
    public static readonly Error NotFound = Error.NotFound("Billing.NotFound", "Không tìm thấy khoản thanh toán.");
    public static readonly Error AlreadyPaid = Error.Conflict("Billing.AlreadyPaid", "Khoản này đã được thanh toán.");
    public static readonly Error NotYourClass = Error.Forbidden("Billing.NotYourClass", "Bạn không thuộc lớp học này.");
    public static readonly Error ClassNotActive = Error.Conflict("Billing.ClassNotActive", "Chỉ lớp đang học chính thức mới thiết lập học phí.");
    public static readonly Error InvalidDay = Error.Validation("Billing.InvalidDay", "Ngày thu học phí phải từ 1 đến 28.");
}

/// <summary>
/// Thiết lập thu học phí cho một lớp (FR-PAY-01): gia sư chọn ngày thu hằng tháng và số buổi/tháng.
/// Mỗi kỳ, job sinh ra một <see cref="TuitionPayment"/>.
/// </summary>
internal sealed class ClassBilling : AggregateRoot
{
    private ClassBilling()
    {
    }

    public long ClassId { get; private set; }

    public long TutorUserId { get; private set; }

    public long StudentUserId { get; private set; }

    public long SubjectId { get; private set; }

    /// <summary>Học phí 1 buổi.</summary>
    public decimal FeePerSession { get; private set; }

    /// <summary>Ngày thu hằng tháng (1–28). Null = gia sư chưa chọn.</summary>
    public int? BillingDay { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static ClassBilling Start(long classId, long tutorId, long studentId, long subjectId, decimal fee, DateTime now) => new()
    {
        ClassId = classId,
        TutorUserId = tutorId,
        StudentUserId = studentId,
        SubjectId = subjectId,
        FeePerSession = fee,
        IsActive = true,
        CreatedAt = now,
    };

    public Result SetBillingDay(int day)
    {
        if (day is < 1 or > 28) return BillingErrors.InvalidDay;
        BillingDay = day;
        return Result.Success();
    }

    public void Stop() => IsActive = false;
}

/// <summary>Một kỳ học phí (bảng tuition_payments). Học viên báo đã chuyển → gia sư xác nhận đã nhận (FR-PAY-03/04).</summary>
internal sealed class TuitionPayment : AggregateRoot
{
    private TuitionPayment()
    {
    }

    public long ClassId { get; private set; }

    public long TutorUserId { get; private set; }

    public long StudentUserId { get; private set; }

    /// <summary>Kỳ thu dạng "yyyy-MM".</summary>
    public string Period { get; private set; } = string.Empty;

    public int Sessions { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly DueDate { get; private set; }

    public PaymentStatus Status { get; private set; }

    public DateTime? StudentConfirmedAt { get; private set; }

    public DateTime? PaidAt { get; private set; }

    public string? LastReminderStage { get; private set; }

    public string? Note { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static TuitionPayment Create(
        long classId, long tutorId, long studentId, string period, int sessions, decimal amount, DateOnly dueDate, string? note, DateTime now) => new()
        {
            ClassId = classId,
            TutorUserId = tutorId,
            StudentUserId = studentId,
            Period = period,
            Sessions = sessions,
            Amount = amount,
            DueDate = dueDate,
            Status = PaymentStatus.Pending,
            Note = note,
            CreatedAt = now,
        };

    public Result ConfirmByStudent(DateTime now)
    {
        if (Status == PaymentStatus.Paid) return BillingErrors.AlreadyPaid;
        Status = PaymentStatus.StudentConfirmed;
        StudentConfirmedAt = now;
        return Result.Success();
    }

    public Result ConfirmByTutor(DateTime now)
    {
        if (Status == PaymentStatus.Paid) return BillingErrors.AlreadyPaid;
        Status = PaymentStatus.Paid;
        PaidAt = now;
        return Result.Success();
    }

    /// <summary>Trả về giai đoạn nhắc cần gửi (nếu có) và ghi nhận để không nhắc trùng.</summary>
    public string? NextReminder(DateOnly today)
    {
        if (Status is PaymentStatus.Paid or PaymentStatus.StudentConfirmed) return null;

        string? stage = null;
        if (today > DueDate) stage = Billing.Contracts.ReminderStages.Overdue;
        else if (today == DueDate) stage = Billing.Contracts.ReminderStages.DueToday;
        else if (today >= DueDate.AddDays(-3)) stage = Billing.Contracts.ReminderStages.BeforeDue;

        if (stage is null || stage == LastReminderStage) return null;
        LastReminderStage = stage;
        if (stage == Billing.Contracts.ReminderStages.Overdue) Status = PaymentStatus.Overdue;
        return stage;
    }
}

/// <summary>
/// Hoa hồng trung tâm thu từ gia sư (FR-COM): tạo khi lớp học chính thức, tính trên doanh thu tháng đầu.
/// </summary>
internal sealed class Commission : AggregateRoot
{
    private Commission()
    {
    }

    public long ClassId { get; private set; }

    public long TutorUserId { get; private set; }

    public long StudentUserId { get; private set; }

    /// <summary>Doanh thu tháng đầu làm cơ sở tính.</summary>
    public decimal BaseAmount { get; private set; }

    public decimal Rate { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly DueDate { get; private set; }

    public CommissionStatus Status { get; private set; }

    public DateTime? PaidAt { get; private set; }

    public long? ConfirmedByAdminId { get; private set; }

    public string? LastReminderStage { get; private set; }

    public string PolicyName { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    public static Commission Create(
        long classId, long tutorId, long studentId, decimal baseAmount, decimal rate, string policy, DateOnly dueDate, DateTime now) => new()
        {
            ClassId = classId,
            TutorUserId = tutorId,
            StudentUserId = studentId,
            BaseAmount = baseAmount,
            Rate = rate,
            Amount = Math.Round(baseAmount * rate, 0),
            PolicyName = policy,
            DueDate = dueDate,
            Status = CommissionStatus.Pending,
            CreatedAt = now,
        };

    public Result MarkPaid(long adminId, DateTime now)
    {
        if (Status == CommissionStatus.Paid) return BillingErrors.AlreadyPaid;
        Status = CommissionStatus.Paid;
        PaidAt = now;
        ConfirmedByAdminId = adminId;
        return Result.Success();
    }

    public string? NextReminder(DateOnly today)
    {
        if (Status == CommissionStatus.Paid) return null;

        string? stage = null;
        if (today > DueDate) stage = Billing.Contracts.ReminderStages.Overdue;
        else if (today == DueDate) stage = Billing.Contracts.ReminderStages.DueToday;
        else if (today >= DueDate.AddDays(-3)) stage = Billing.Contracts.ReminderStages.BeforeDue;

        if (stage is null || stage == LastReminderStage) return null;
        LastReminderStage = stage;
        if (stage == Billing.Contracts.ReminderStages.Overdue) Status = CommissionStatus.Overdue;
        return stage;
    }
}
