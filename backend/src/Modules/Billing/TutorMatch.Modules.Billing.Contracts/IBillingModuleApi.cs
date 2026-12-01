using TutorMatch.Application.Abstractions.Events;

namespace TutorMatch.Modules.Billing.Contracts;

/// <summary>Service contract của module Billing (FR-PAY, FR-COM).</summary>
public interface IBillingModuleApi
{
    Task<RevenueStats> GetRevenueStatsAsync(CancellationToken cancellationToken = default);

    Task<TutorIncomeStats> GetTutorIncomeAsync(long tutorUserId, DateTime nowUtc, CancellationToken cancellationToken = default);
}

/// <param name="CommissionPaidByMonth">"yyyy-MM" → tổng hoa hồng đã thu.</param>
public sealed record RevenueStats(
    decimal TotalCommissionPaid,
    decimal TotalCommissionPending,
    decimal TotalCommissionOverdue,
    decimal TotalTuitionPaid,
    IReadOnlyDictionary<string, decimal> CommissionPaidByMonth,
    IReadOnlyDictionary<string, decimal> TuitionPaidByMonth);

public sealed record TutorIncomeStats(
    decimal IncomeThisMonth,
    decimal UnpaidTuition,
    decimal CommissionDue,
    IReadOnlyDictionary<string, decimal> IncomeByMonth);

public static class ReminderStages
{
    public const string BeforeDue = "BeforeDue";
    public const string DueToday = "DueToday";
    public const string Overdue = "Overdue";
}

/// <summary>FR-PAY-02: nhắc đóng học phí (trước hạn / đến hạn / quá hạn).</summary>
public sealed record TuitionReminderIntegrationEvent(
    long PaymentId, long ClassId, long StudentUserId, long TutorUserId, decimal Amount, DateOnly DueDate, string Stage) : IntegrationEvent;

/// <summary>Học viên báo đã chuyển tiền / gia sư xác nhận đã nhận (FR-PAY-03/04).</summary>
public sealed record TuitionConfirmedIntegrationEvent(
    long PaymentId, long StudentUserId, long TutorUserId, decimal Amount, bool ByTutor) : IntegrationEvent;

/// <summary>FR-COM-01/02: tạo khoản hoa hồng khi lớp học chính thức.</summary>
public sealed record CommissionCreatedIntegrationEvent(long CommissionId, long TutorUserId, decimal Amount, DateOnly DueDate) : IntegrationEvent;

/// <summary>FR-COM-03: nhắc trước hạn, đến hạn, quá hạn thanh toán hoa hồng.</summary>
public sealed record CommissionReminderIntegrationEvent(long CommissionId, long TutorUserId, decimal Amount, DateOnly DueDate, string Stage)
    : IntegrationEvent;

public sealed record CommissionPaidIntegrationEvent(long CommissionId, long TutorUserId, decimal Amount) : IntegrationEvent;
