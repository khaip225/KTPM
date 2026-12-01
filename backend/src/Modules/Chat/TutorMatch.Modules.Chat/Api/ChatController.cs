using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Chat.Infrastructure.Features;

namespace TutorMatch.Modules.Chat.Api;

/// <summary>Nhắn tin 1-1 (UC10). Realtime: SignalR /hubs/chat (sự kiện message, read, presence, typing).</summary>
[Route("api/v1/chat")]
[Tags("Chat")]
[Authorize]
internal sealed class ChatController : ApiControllerBase
{
    [HttpGet("rooms")]
    public async Task<IActionResult> Rooms(CancellationToken ct) => FromResult(await Sender.Send(new GetMyRoomsQuery(), ct));

    /// <summary>Mở cuộc trò chuyện với một người (tạo mới nếu chưa có).</summary>
    [HttpPost("rooms")]
    public async Task<IActionResult> Open(OpenRoomBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new OpenRoomCommand(body.UserId), ct));

    [HttpGet("rooms/{roomId:long}/messages")]
    public async Task<IActionResult> Messages(long roomId, [FromQuery] long? beforeId, [FromQuery] int take = 50, CancellationToken ct = default) =>
        FromResult(await Sender.Send(new GetMessagesQuery(roomId, beforeId, take), ct));

    [HttpPost("rooms/{roomId:long}/messages")]
    public async Task<IActionResult> Send(long roomId, SendBody body, CancellationToken ct) =>
        FromResult(await Sender.Send(new SendMessageCommand(roomId, body.Content, null), ct));

    /// <summary>Gửi ảnh / tệp PDF (FR-CHAT-02), kèm chú thích tuỳ chọn.</summary>
    [HttpPost("rooms/{roomId:long}/attachments")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> SendFile(long roomId, IFormFile file, [FromForm] string? content, CancellationToken ct) =>
        FromResult(await Sender.Send(new SendMessageCommand(roomId, content, file.ToFileUpload()), ct));

    [HttpPost("rooms/{roomId:long}/read")]
    public async Task<IActionResult> Read(long roomId, CancellationToken ct) =>
        FromResult(await Sender.Send(new MarkRoomReadCommand(roomId), ct));
}

internal sealed record OpenRoomBody(long UserId);

internal sealed record SendBody(string? Content);
