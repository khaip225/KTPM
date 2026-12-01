using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Billing.Infrastructure.Features;

namespace TutorMatch.Modules.Billing.Api;

/// <summary>Học phí (học viên & gia sư) và hoa hồng của gia sư (UC08, FR-PAY, FR-COM).</summary>
[Route("api/v1/billing")]
[Tags("Billing")]
[Authorize(Roles = $"{Roles.Student},{Roles.Tutor}")]
internal sealed class BillingController : ApiControllerBase
{
    /// <summary>Tổng hợp: lớp đang thu phí, các kỳ học phí, hoa hồng (gia sư) và thu nhập (gia sư).</summary>
    [HttpGet("me")]
    public async Task<IActionResult> Mine(CancellationToken ct) => FromResult(await Sender.Send(new GetMyBillingQuery(), ct));

    /// <summary>Gia sư chọn ngày thu học phí hằng tháng (1–28).</summary>
    [HttpPut("classes/{classId:long}/billing-day")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> SetBillingDay(long classId, BillingDayBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new SetBillingDayCommand(classId, body.Day), ct));

    /// <summary>Gia sư lập kỳ học phí tháng này ngay (không chờ đến ngày thu).</summary>
    [HttpPost("classes/{classId:long}/payments")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> CreatePayment(long classId, CreatePaymentBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new CreatePaymentCommand(classId, body.Sessions, body.Note), ct));

    /// <summary>Học viên: "tôi đã chuyển khoản" · Gia sư: "tôi đã nhận tiền" (FR-PAY-03/04).</summary>
    [HttpPost("payments/{paymentId:long}/confirm")]
    public async Task<IActionResult> Confirm(long paymentId, CancellationToken ct) =>
        FromResult(await Sender.Send(new ConfirmPaymentCommand(paymentId), ct));
}

/// <summary>Admin: theo dõi & xác nhận hoa hồng, doanh thu trung tâm (FR-COM-04).</summary>
[Route("api/v1/admin/billing")]
[Tags("Admin · Billing")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminBillingController : ApiControllerBase
{
    /// <summary>status = Pending | Paid | Overdue.</summary>
    [HttpGet("commissions")]
    public async Task<IActionResult> Commissions([FromQuery] string? status, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetCommissionsQuery(status), ct));

    [HttpPost("commissions/{id:long}/mark-paid")]
    public async Task<IActionResult> MarkPaid(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new MarkCommissionPaidCommand(id), ct));

    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue(CancellationToken ct) => FromResult(await Sender.Send(new GetRevenueQuery(), ct));
}

internal sealed record BillingDayBody(int Day);

internal sealed record CreatePaymentBody(int? Sessions, string? Note);
