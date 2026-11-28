using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Identity.Application.Admin;
using TutorMatch.Modules.Identity.Application.Auth;

namespace TutorMatch.Modules.Identity.Api;

/// <summary>Xác thực (FR-AUTH). Giới hạn tần suất gọi để chống dò mật khẩu / spam OTP.</summary>
[Route("api/v1/auth")]
[Tags("Auth")]
[EnableRateLimiting(IdentityModule.AuthRateLimitPolicy)]
internal sealed class AuthController : ApiControllerBase
{
    /// <summary>Đăng ký tài khoản Gia sư / Học viên. Trả về thông tin OTP đã gửi.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(RegisterCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    [HttpPost("verify-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyOtp(VerifyOtpCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    [HttpPost("resend-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendOtp(ResendOtpCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(RefreshSessionCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(LogoutCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));
}

/// <summary>Admin quản lý tài khoản: tạo, khoá/mở khoá, xoá.</summary>
[Route("api/v1/admin/accounts")]
[Tags("Admin · Accounts")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminAccountsController : ApiControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateAccountByAdminCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    [HttpPut("{id:long}/status")]
    public async Task<IActionResult> ChangeStatus(long id, ChangeStatusRequest request, CancellationToken ct) =>
        FromResult(await Sender.Send(new ChangeAccountStatusCommand(id, request.Status), ct));

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new DeleteAccountCommand(id), ct));
}

internal sealed record ChangeStatusRequest(string Status);
