using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Moderation.Infrastructure.Features;

namespace TutorMatch.Modules.Moderation.Api;

/// <summary>Admin: hàng đợi nội dung bị bộ lọc giữ lại (FR-MOD-04).</summary>
[Route("api/v1/admin/moderation")]
[Tags("Admin · Moderation")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminModerationController : ApiControllerBase
{
    /// <summary>status = Pending | Approved | Rejected; type = Post | Review | Bio.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] string? type, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetModerationQueueQuery(status, type), ct));

    [HttpPost("{id:long}/approve")]
    public async Task<IActionResult> Approve(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new DecideModerationCommand(id, Approve: true, Note: null), ct));

    [HttpPost("{id:long}/reject")]
    public async Task<IActionResult> Reject(long id, NoteBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new DecideModerationCommand(id, Approve: false, body.Note), ct));
}

internal sealed record NoteBody(string? Note);
