using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Reviews.Infrastructure.Features;

namespace TutorMatch.Modules.Reviews.Api;

/// <summary>Đánh giá gia sư (UC09, FR-RATE).</summary>
[Route("api/v1")]
[Tags("Reviews")]
[Authorize]
internal sealed class ReviewsController : ApiControllerBase
{
    /// <summary>Công khai: đánh giá đã hiển thị của một gia sư + thống kê theo tiêu chí.</summary>
    [HttpGet("tutors/{tutorId:long}/reviews")]
    [AllowAnonymous]
    public async Task<IActionResult> OfTutor(long tutorId, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetTutorReviewsQuery(tutorId, IncludeHidden: false), ct));

    /// <summary>Gia sư: đánh giá về CHÍNH MÌNH (gồm cả bài đang chờ duyệt / đã ẩn để biết trạng thái).</summary>
    [HttpGet("reviews/about-me")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> AboutMe([FromServices] ICurrentUser me, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetTutorReviewsQuery(me.UserId!.Value, IncludeHidden: true), ct));

    [HttpPost("reviews/{reviewId:long}/reply")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> Reply(long reviewId, ReplyBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new ReplyReviewCommand(reviewId, body.Reply), ct));

    /// <summary>Học viên: đánh giá mình đã viết.</summary>
    [HttpGet("reviews/mine")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Mine(CancellationToken ct) => FromResult(await Sender.Send(new GetMyWrittenReviewsQuery(), ct));

    /// <summary>Học viên: các lớp có thể đánh giá (ACTIVE/COMPLETED, chưa đánh giá).</summary>
    [HttpGet("reviews/eligible")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Eligible(CancellationToken ct) => FromResult(await Sender.Send(new GetEligibleClassesQuery(), ct));

    [HttpPost("reviews")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Write(WriteReviewCommand command, CancellationToken ct) => FromResult(await Sender.Send(command, ct));

    [HttpPost("reviews/{reviewId:long}/report")]
    public async Task<IActionResult> Report(long reviewId, ReasonBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new ReportReviewCommand(reviewId, body.Reason ?? ""), ct));
}

/// <summary>Admin: quản lý đánh giá & báo cáo (FR-RATE-05).</summary>
[Route("api/v1/admin/reviews")]
[Tags("Admin · Reviews")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminReviewsController : ApiControllerBase
{
    /// <summary>status = Published | PendingReview | Hidden; reported = true → chỉ bài đang bị báo cáo.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] bool reported = false, CancellationToken ct = default) =>
        FromResult(await Sender.Send(new AdminListReviewsQuery(status, reported), ct));

    [HttpPost("{reviewId:long}/hide")]
    public async Task<IActionResult> Hide(long reviewId, ReasonBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new SetReviewVisibilityCommand(reviewId, Visible: false, body.Reason), ct));

    [HttpPost("{reviewId:long}/show")]
    public async Task<IActionResult> Show(long reviewId, CancellationToken ct) =>
        FromResult(await Sender.Send(new SetReviewVisibilityCommand(reviewId, Visible: true, null), ct));

    [HttpGet("reports")]
    public async Task<IActionResult> Reports([FromQuery] string? status, CancellationToken ct) =>
        FromResult(await Sender.Send(new AdminListReportsQuery(status), ct));

    [HttpPost("reports/{reportId:long}/dismiss")]
    public async Task<IActionResult> Dismiss(long reportId, ReasonBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new DismissReportCommand(reportId, body.Reason), ct));
}

internal sealed record ReplyBody(string Reply);

internal sealed record ReasonBody(string? Reason);
