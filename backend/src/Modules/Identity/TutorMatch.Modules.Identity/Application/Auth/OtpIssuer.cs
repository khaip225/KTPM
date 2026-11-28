using Microsoft.Extensions.Options;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Identity.Domain;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Identity.Application.Auth;

/// <summary>Dịch vụ ứng dụng: phát OTP mới (vô hiệu mã cũ, áp dụng thời gian chờ gửi lại) và gửi qua kênh cấu hình.</summary>
internal sealed class OtpIssuer(
    IOtpCodeRepository otpCodes,
    ITokenService tokens,
    IOtpSender sender,
    IDateTimeProvider clock,
    IOptions<OtpOptions> options)
{
    private OtpOptions Options => options.Value;

    /// <summary>Tạo OTP và thêm vào UoW (chưa SaveChanges). Trả về mã gốc để gửi đi.</summary>
    public async Task<Result<(string Code, DateTime ExpiresAt)>> IssueAsync(
        Account account, OtpPurpose purpose, bool enforceCooldown, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        if (enforceCooldown)
        {
            var latest = await otpCodes.GetLatestAsync(account.Id, purpose, cancellationToken);
            var waitUntil = latest?.CreatedAt.AddSeconds(Options.ResendCooldownSeconds);
            if (waitUntil > now)
                return IdentityErrors.OtpCooldown((int)Math.Ceiling((waitUntil.Value - now).TotalSeconds));
        }

        foreach (var old in await otpCodes.GetUsableAsync(account.Id, purpose, now, cancellationToken))
            old.Invalidate(now);

        var code = tokens.GenerateOtp();
        var otp = OtpCode.Issue(account.Id, tokens.HashSecret(code), purpose, now, TimeSpan.FromMinutes(Options.ExpiryMinutes));
        otpCodes.Add(otp);

        return (code, otp.ExpiresAt);
    }

    public Task SendAsync(Account account, string code, OtpPurpose purpose, DateTime expiresAt, CancellationToken cancellationToken) =>
        sender.SendAsync(new OtpMessage(account.Email, account.Phone, code, purpose, expiresAt), cancellationToken);

    public OtpIssuedResponse ToResponse(Account account, string code, DateTime expiresAt) =>
        new(account.Id, account.Email, sender.Channel, expiresAt, Options.ExposeInResponse ? code : null);
}
