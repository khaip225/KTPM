using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Support.Infrastructure;

namespace TutorMatch.Modules.Support.Api;

/// <summary>Hộp thư cứu cánh — yêu cầu hỗ trợ của học viên / gia sư (UC12, FR-TICKET).</summary>
[Route("api/v1/support/tickets")]
[Tags("Support")]
[Authorize]
internal sealed class SupportTicketsController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Mine(CancellationToken ct) => FromResult(await Sender.Send(new GetMyTicketsQuery(), ct));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken ct) => FromResult(await Sender.Send(new GetTicketQuery(id), ct));

    /// <summary>Tạo yêu cầu (multipart: title, category, content, file tuỳ chọn).</summary>
    [HttpPost]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Create([FromForm] string title, [FromForm] string category, [FromForm] string content, IFormFile? file,
        CancellationToken ct) =>
        FromResult(await Sender.Send(new CreateTicketCommand(title, category, content, file?.ToFileUpload()), ct));

    /// <summary>Trả lời (multipart: content, file tuỳ chọn). Dùng chung cho admin.</summary>
    [HttpPost("{id:long}/messages")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Reply(long id, [FromForm] string? content, IFormFile? file, CancellationToken ct) =>
        FromResult(await Sender.Send(new ReplyTicketCommand(id, content, file?.ToFileUpload()), ct));

    [HttpPost("{id:long}/close")]
    public async Task<IActionResult> Close(long id, CancellationToken ct) => FromResult(await Sender.Send(new CloseTicketCommand(id), ct));
}

/// <summary>Admin: tiếp nhận, phân loại ưu tiên, cập nhật trạng thái ticket (FR-TICKET-03/04).</summary>
[Route("api/v1/admin/support/tickets")]
[Tags("Admin · Support")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminSupportController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] string? priority, [FromQuery] string? category,
        CancellationToken ct) =>
        FromResult(await Sender.Send(new AdminListTicketsQuery(status, priority, category), ct));

    [HttpPatch("{id:long}")]
    public async Task<IActionResult> Update(long id, UpdateTicketBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new UpdateTicketCommand(id, body.Status, body.Priority), ct));
}

internal sealed record UpdateTicketBody(string? Status, string? Priority);
