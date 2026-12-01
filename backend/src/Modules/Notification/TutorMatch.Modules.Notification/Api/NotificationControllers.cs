using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Notification.Infrastructure.Features;

namespace TutorMatch.Modules.Notification.Api;

/// <summary>Thông báo của người dùng đang đăng nhập (UC11). Realtime: kết nối SignalR /hubs/notifications.</summary>
[Route("api/v1/me/notifications")]
[Tags("Notification")]
[Authorize]
internal sealed class MyNotificationsController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool unreadOnly = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        FromResult(await Sender.Send(new GetMyNotificationsQuery(unreadOnly, page, pageSize), ct));

    [HttpPost("{id:long}/read")]
    public async Task<IActionResult> MarkRead(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new MarkNotificationsReadCommand(id), ct));

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct) =>
        FromResult(await Sender.Send(new MarkNotificationsReadCommand(null), ct));
}

/// <summary>FR-NOTI-03: gia sư gửi thông báo nội bộ cho học sinh của lớp mình.</summary>
[Route("api/v1/classes/{classId:long}/notices")]
[Tags("Notification")]
[Authorize(Roles = Roles.Tutor)]
internal sealed class ClassNoticeController : ApiControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Send(long classId, NoticeBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new SendCampaignCommand(body.Title, body.Content, "Class", classId), ct));
}

/// <summary>FR-NOTI-02: admin gửi thông báo tới toàn hệ thống / chỉ gia sư / chỉ học viên.</summary>
[Route("api/v1/admin/notifications")]
[Tags("Admin · Notification")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminNotificationsController : ApiControllerBase
{
    [HttpGet("campaigns")]
    public async Task<IActionResult> Campaigns(CancellationToken ct) => FromResult(await Sender.Send(new GetCampaignsQuery(), ct));

    [HttpPost("campaigns")]
    public async Task<IActionResult> Send(SendCampaignCommand command, CancellationToken ct) => FromResult(await Sender.Send(command, ct));
}

internal sealed record NoticeBody(string Title, string Content);
