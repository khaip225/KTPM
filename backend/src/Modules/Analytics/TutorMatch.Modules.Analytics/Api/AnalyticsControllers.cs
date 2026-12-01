using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Analytics.Contracts;
using TutorMatch.Modules.Analytics.Infrastructure;

namespace TutorMatch.Modules.Analytics.Api;

/// <summary>Admin: thống kê, báo cáo, gợi ý AI, nhật ký hệ thống (UC13, FR-DASH-ADMIN).</summary>
[Route("api/v1/admin/analytics")]
[Tags("Admin · Analytics")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminAnalyticsController : ApiControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct) => FromResult(await Sender.Send(new GetAdminDashboardQuery(), ct));

    /// <summary>Nhận định bằng Gemini (nếu cấu hình Ai:Gemini:ApiKey), ngược lại tóm tắt từ thuật toán luật.</summary>
    [HttpGet("ai-insight")]
    public async Task<IActionResult> AiInsight(CancellationToken ct) => FromResult(await Sender.Send(new GetAiInsightQuery(), ct));

    [HttpGet("logs")]
    public async Task<IActionResult> Logs([FromQuery] long? userId, [FromQuery] string? module, [FromQuery] int take = 100, CancellationToken ct = default) =>
        FromResult(await Sender.Send(new GetLogsQuery(userId, module, take), ct));

    /// <summary>Hoạt động gần đây của một người dùng (màn chi tiết người dùng).</summary>
    [HttpGet("users/{userId:long}/activity")]
    public async Task<IActionResult> UserActivity(long userId, [FromServices] IAnalyticsModuleApi api, CancellationToken ct) =>
        Ok(await api.GetUserActivityAsync(userId, 30, ct));
}

/// <summary>Gia sư: dashboard thu nhập, lịch dạy hôm nay, gợi ý tối ưu (FR-DASH-TUTOR).</summary>
[Route("api/v1/tutor/dashboard")]
[Tags("Analytics")]
[Authorize(Roles = Roles.Tutor)]
internal sealed class TutorDashboardController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => FromResult(await Sender.Send(new GetTutorDashboardQuery(), ct));
}
