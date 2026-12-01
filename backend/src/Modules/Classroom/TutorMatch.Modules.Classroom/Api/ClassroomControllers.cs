using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Classroom.Application;

namespace TutorMatch.Modules.Classroom.Api;

/// <summary>Lớp học (UC06) — học thử (FR-TRIAL) — lịch học (FR-SCHEDULE).</summary>
[Route("api/v1/classes")]
[Tags("Classroom")]
[Authorize]
internal sealed class ClassesController : ApiControllerBase
{
    /// <summary>Lớp của người dùng đang đăng nhập (gia sư hoặc học viên).</summary>
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct) => FromResult(await Sender.Send(new GetMyClassesQuery(), ct));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id, CancellationToken ct) => FromResult(await Sender.Send(new GetClassDetailQuery(id), ct));

    /// <summary>FR-TRIAL-03: học viên xác nhận học chính thức → ACTIVE.</summary>
    [HttpPost("{id:long}/confirm")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Confirm(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new ChangeClassStatusCommand(id, ClassAction.Confirm, null), ct));

    /// <summary>FR-TRIAL-03: học viên không học tiếp sau học thử → CANCELLED.</summary>
    [HttpPost("{id:long}/decline-trial")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> DeclineTrial(long id, ReasonBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new ChangeClassStatusCommand(id, ClassAction.DeclineTrial, body.Reason), ct));

    [HttpPost("{id:long}/cancel")]
    public async Task<IActionResult> Cancel(long id, ReasonBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new ChangeClassStatusCommand(id, ClassAction.Cancel, body.Reason), ct));

    [HttpPost("{id:long}/complete")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> Complete(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new ChangeClassStatusCommand(id, ClassAction.Complete, null), ct));

    // ---------------- Lịch học ----------------

    /// <summary>
    /// FR-SCHEDULE-01: thêm buổi học. Gửi <c>slots</c> (danh sách giờ) HOẶC <c>weekly</c>
    /// (lặp hằng tuần: startDate, days [0=CN..6=T7], startTime "19:00", durationMinutes, weeks, timeZoneOffsetMinutes).
    /// </summary>
    [HttpPost("{id:long}/sessions")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> AddSessions(long id, AddSessionsBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new AddSessionsCommand(id, body.Slots, body.Weekly, body.Note), ct));

    [HttpPut("{id:long}/sessions/{sessionId:long}")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> Reschedule(long id, long sessionId, SlotInput slot, CancellationToken ct) =>
        FromResult(await Sender.Send(new ChangeSessionCommand(id, sessionId, SessionAction.Reschedule, slot, null), ct));

    [HttpPost("{id:long}/sessions/{sessionId:long}/cancel")]
    public async Task<IActionResult> CancelSession(long id, long sessionId, ReasonBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new ChangeSessionCommand(id, sessionId, SessionAction.Cancel, null, body.Reason), ct));

    [HttpPost("{id:long}/sessions/{sessionId:long}/makeup")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> Makeup(long id, long sessionId, SlotInput slot, CancellationToken ct) =>
        FromResult(await Sender.Send(new ChangeSessionCommand(id, sessionId, SessionAction.Makeup, slot, null), ct));

    [HttpPost("{id:long}/sessions/{sessionId:long}/complete")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> CompleteSession(long id, long sessionId, CancellationToken ct) =>
        FromResult(await Sender.Send(new ChangeSessionCommand(id, sessionId, SessionAction.Complete, null, null), ct));
}

/// <summary>FR-SCHEDULE-04: lịch học tổng hợp của người dùng (đồng bộ 2 phía).</summary>
[Route("api/v1/me/schedule")]
[Tags("Classroom")]
[Authorize]
internal sealed class MyScheduleController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetMyScheduleQuery(from, to), ct));
}

[Route("api/v1/admin/classes")]
[Tags("Admin · Classes")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminClassesController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        CancellationToken ct = default) =>
        FromResult(await Sender.Send(new GetClassesForAdminQuery(status, page, pageSize), ct));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id, CancellationToken ct) => FromResult(await Sender.Send(new GetClassDetailQuery(id), ct));
}

internal sealed record ReasonBody(string? Reason);

internal sealed record AddSessionsBody(IReadOnlyList<SlotInput>? Slots, WeeklyPattern? Weekly, string? Note);
