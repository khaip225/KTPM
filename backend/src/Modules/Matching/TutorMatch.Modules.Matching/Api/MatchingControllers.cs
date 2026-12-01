using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Matching.Application.Posts;
using TutorMatch.Modules.Matching.Application.Requests;
using TutorMatch.Modules.Matching.Application.Tutors;

namespace TutorMatch.Modules.Matching.Api;

/// <summary>Tìm & xem gia sư (FR-MATCH-01, FR-MATCH-02) — công khai.</summary>
[Route("api/v1/tutors")]
[Tags("Matching · Tutors")]
[AllowAnonymous]
internal sealed class TutorsController : ApiControllerBase
{
    /// <summary>
    /// Lọc + xếp hạng gia sư. sort = best | rating | price_asc | price_desc | distance | experience.
    /// Truyền latitude/longitude để tính khoảng cách; maxDistanceKm để giới hạn bán kính.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] long? subjectId, [FromQuery] decimal? minFee, [FromQuery] decimal? maxFee, [FromQuery] decimal? minRating,
        [FromQuery] int? minExperience, [FromQuery] string? mode, [FromQuery] string? gender, [FromQuery] string? keyword,
        [FromQuery] decimal? latitude, [FromQuery] decimal? longitude, [FromQuery] decimal? maxDistanceKm, [FromQuery] decimal? budget,
        [FromQuery] string? sort, [FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken ct = default) =>
        FromResult(await Sender.Send(new SearchTutorsQuery(
            subjectId, minFee, maxFee, minRating, minExperience, mode, gender, keyword, latitude, longitude, maxDistanceKm, budget,
            sort, page, pageSize), ct));

    [HttpGet("{tutorUserId:long}")]
    public async Task<IActionResult> Get(long tutorUserId, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetTutorQuery(tutorUserId), ct));
}

/// <summary>Bài đăng tìm gia sư (FR-POST) và ứng tuyển.</summary>
[Route("api/v1/posts")]
[Tags("Matching · Posts")]
[Authorize]
internal sealed class PostsController : ApiControllerBase
{
    [HttpPost]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Create(CreatePostCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    /// <summary>Bài đăng của học viên đang đăng nhập.</summary>
    [HttpGet("mine")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Mine(CancellationToken ct) => FromResult(await Sender.Send(new GetMyPostsQuery(), ct));

    /// <summary>FR-POST-02: gia sư duyệt các bài đang mở.</summary>
    [HttpGet]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> Browse(
        [FromQuery] long? subjectId, [FromQuery] string? mode, [FromQuery] decimal? minFee, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken ct = default) =>
        FromResult(await Sender.Send(new BrowseOpenPostsQuery(subjectId, mode, minFee, search, page, pageSize), ct));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id, CancellationToken ct) => FromResult(await Sender.Send(new GetPostDetailQuery(id), ct));

    [HttpPost("{id:long}/close")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Close(long id, CancellationToken ct) => FromResult(await Sender.Send(new ClosePostCommand(id), ct));

    /// <summary>Gợi ý gia sư phù hợp nhất cho bài đăng (auto-ranking).</summary>
    [HttpGet("{id:long}/recommended-tutors")]
    [Authorize(Roles = $"{Roles.Student},{Roles.Admin}")]
    public async Task<IActionResult> Recommended(long id, [FromQuery] int top = 5, CancellationToken ct = default) =>
        FromResult(await Sender.Send(new GetRecommendedTutorsQuery(id, top), ct));

    // ---------- Ứng tuyển ----------
    [HttpPost("{id:long}/applications")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> Apply(long id, ApplyRequest request, CancellationToken ct) =>
        FromResult(await Sender.Send(new ApplyToPostCommand(id, request.Message, request.ProposedFee), ct));

    [HttpDelete("{id:long}/applications/mine")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> Withdraw(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new WithdrawApplicationCommand(id), ct));

    [HttpPost("{id:long}/applications/{applicationId:long}/accept")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Accept(long id, long applicationId, CancellationToken ct) =>
        FromResult(await Sender.Send(new AcceptApplicationCommand(id, applicationId), ct));

    [HttpPost("{id:long}/applications/{applicationId:long}/reject")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Reject(long id, long applicationId, CancellationToken ct) =>
        FromResult(await Sender.Send(new RejectApplicationCommand(id, applicationId), ct));
}

/// <summary>Đơn ứng tuyển của gia sư đang đăng nhập.</summary>
[Route("api/v1/me/applications")]
[Tags("Matching · Posts")]
[Authorize(Roles = Roles.Tutor)]
internal sealed class MyApplicationsController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => FromResult(await Sender.Send(new GetMyApplicationsQuery(), ct));
}

/// <summary>Đặt lịch / học thử trực tiếp với gia sư (FR-MATCH-03).</summary>
[Route("api/v1/class-requests")]
[Tags("Matching · Class requests")]
[Authorize]
internal sealed class ClassRequestsController : ApiControllerBase
{
    [HttpPost]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Create(CreateClassRequestCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    /// <summary>Học viên: yêu cầu đã gửi. Gia sư: yêu cầu nhận được.</summary>
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct) =>
        FromResult(await Sender.Send(new GetMyClassRequestsQuery(AsTutor: User.IsInRole(Roles.Tutor)), ct));

    [HttpPost("{id:long}/accept")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> Accept(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new RespondClassRequestCommand(id, Accept: true, Reason: null), ct));

    [HttpPost("{id:long}/reject")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> Reject(long id, ReasonRequest request, CancellationToken ct) =>
        FromResult(await Sender.Send(new RespondClassRequestCommand(id, Accept: false, request.Reason), ct));

    [HttpPost("{id:long}/cancel")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new CancelClassRequestCommand(id), ct));
}

/// <summary>Admin: quản lý / duyệt bài đăng (FR-MOD-04).</summary>
[Route("api/v1/admin/posts")]
[Tags("Admin · Posts")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminPostsController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? status, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        CancellationToken ct = default) =>
        FromResult(await Sender.Send(new GetPostsForAdminQuery(status, search, page, pageSize), ct));

    [HttpPost("{id:long}/approve")]
    public async Task<IActionResult> Approve(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new ModeratePostCommand(id, Approve: true, Reason: null), ct));

    [HttpPost("{id:long}/reject")]
    public async Task<IActionResult> Reject(long id, ReasonRequest request, CancellationToken ct) =>
        FromResult(await Sender.Send(new ModeratePostCommand(id, Approve: false, request.Reason), ct));
}

internal sealed record ApplyRequest(string? Message, decimal? ProposedFee);

internal sealed record ReasonRequest(string? Reason);
