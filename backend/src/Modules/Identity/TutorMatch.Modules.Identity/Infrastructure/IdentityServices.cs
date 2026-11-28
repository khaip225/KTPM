using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Security;
using TutorMatch.Modules.Identity.Application;
using TutorMatch.Modules.Identity.Application.Auth;
using TutorMatch.Modules.Identity.Contracts;
using TutorMatch.Modules.Identity.Domain;

namespace TutorMatch.Modules.Identity.Infrastructure;

/// <summary>BCrypt (NFR 4.2: "BCrypt password hashing"), work factor 11.</summary>
internal sealed class BCryptPasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 11;

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public bool Verify(string password, string passwordHash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, passwordHash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }
}

internal sealed class JwtTokenService(IOptions<JwtOptions> options, IDateTimeProvider clock) : ITokenService
{
    private JwtOptions Options => options.Value;

    public TimeSpan RefreshTokenLifetime => TimeSpan.FromDays(Options.RefreshTokenDays);

    public AccessToken CreateAccessToken(Account account)
    {
        var expiresAt = clock.UtcNow.AddMinutes(Options.AccessTokenMinutes);
        var claims = new[]
        {
            new Claim(TutorMatchClaims.Subject, account.Id.ToString()),
            new Claim(TutorMatchClaims.Email, account.Email),
            new Claim(TutorMatchClaims.Role, AccountDto.RoleName(account.Role)),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
        };

        var token = new JwtSecurityToken(
            issuer: Options.Issuer,
            audience: Options.Audience,
            claims: claims,
            notBefore: clock.UtcNow,
            expires: expiresAt,
            signingCredentials: new SigningCredentials(Options.GetSecurityKey(), SecurityAlgorithms.HmacSha256));

        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    public string GenerateRefreshToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));

    public string GenerateOtp() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    public string HashSecret(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

// ---------------- Strategy: kênh gửi OTP ----------------

/// <summary>Dev: in OTP ra log của API (xem trong cửa sổ Output/console của Visual Studio).</summary>
internal sealed class ConsoleOtpSender(ILogger<ConsoleOtpSender> logger) : IOtpSender
{
    public string Channel => "Console";

    public Task SendAsync(OtpMessage message, CancellationToken cancellationToken)
    {
        logger.LogWarning("[OTP] Mã {Purpose} cho {Email}: {Code} (hết hạn {ExpiresAt:HH:mm:ss} UTC)",
            message.Purpose, message.Email, message.Code, message.ExpiresAt);
        return Task.CompletedTask;
    }
}

internal sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; init; } = string.Empty;
    public int Port { get; init; } = 587;
    public bool EnableSsl { get; init; } = true;
    public string UserName { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string From { get; init; } = "TutorMatch <no-reply@tutormatch.vn>";
}

/// <summary>Gửi OTP qua email SMTP (vd. Gmail App Password, Mailtrap).</summary>
internal sealed class EmailOtpSender(IOptions<SmtpOptions> options) : IOtpSender
{
    public string Channel => "Email";

    public async Task SendAsync(OtpMessage message, CancellationToken cancellationToken)
    {
        var smtp = options.Value;
        using var client = new SmtpClient(smtp.Host, smtp.Port)
        {
            EnableSsl = smtp.EnableSsl,
            Credentials = new NetworkCredential(smtp.UserName, smtp.Password),
        };

        using var mail = new MailMessage
        {
            From = new MailAddress(smtp.From),
            Subject = "TutorMatch - Mã xác thực tài khoản",
            IsBodyHtml = true,
            Body = $"""
                <p>Xin chào,</p>
                <p>Mã xác thực TutorMatch của bạn là: <b style="font-size:20px;letter-spacing:4px">{message.Code}</b></p>
                <p>Mã có hiệu lực đến {message.ExpiresAt.ToLocalTime():HH:mm dd/MM/yyyy}. Không chia sẻ mã này cho bất kỳ ai.</p>
                """,
        };
        mail.To.Add(message.Email);

        await client.SendMailAsync(mail, cancellationToken);
    }
}

// ---------------- Contract cho module khác ----------------
internal sealed class IdentityModuleApi(IdentityDbContext db) : IIdentityModuleApi
{
    public async Task<AccountInfo?> GetAccountAsync(long accountId, CancellationToken cancellationToken = default)
    {
        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId, cancellationToken);
        return account is null
            ? null
            : new AccountInfo(account.Id, account.Email, account.Phone, AccountDto.RoleName(account.Role),
                account.Status.ToString(), account.EmailVerified, account.LastLoginAt, account.CreatedAt);
    }
}
