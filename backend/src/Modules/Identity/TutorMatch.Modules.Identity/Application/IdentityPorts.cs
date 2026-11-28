using TutorMatch.Modules.Identity.Domain;
using TutorMatch.SharedKernel.Persistence;

namespace TutorMatch.Modules.Identity.Application;

internal interface IIdentityUnitOfWork : IUnitOfWork;

internal interface IAccountRepository : IRepository<Account>
{
    Task<Account?> GetByEmailAsync(string email, CancellationToken cancellationToken);

    /// <summary>Đăng nhập bằng email hoặc số điện thoại.</summary>
    Task<Account?> GetByIdentifierAsync(string identifier, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken);

    Task<bool> PhoneExistsAsync(string phone, CancellationToken cancellationToken);
}

internal interface IOtpCodeRepository : IRepository<OtpCode>
{
    Task<OtpCode?> GetLatestAsync(long accountId, OtpPurpose purpose, CancellationToken cancellationToken);

    Task<IReadOnlyList<OtpCode>> GetUsableAsync(long accountId, OtpPurpose purpose, DateTime now, CancellationToken cancellationToken);
}

internal interface IRefreshTokenRepository : IRepository<RefreshToken>
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task<IReadOnlyList<RefreshToken>> GetActiveForAccountAsync(long accountId, DateTime now, CancellationToken cancellationToken);
}

/// <summary>Băm mật khẩu (BCrypt — NFR 4.2).</summary>
internal interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);
}

/// <summary>Phát JWT access token + refresh token ngẫu nhiên; băm token/OTP để lưu DB.</summary>
internal interface ITokenService
{
    AccessToken CreateAccessToken(Account account);

    string GenerateRefreshToken();

    string GenerateOtp();

    string HashSecret(string value);

    TimeSpan RefreshTokenLifetime { get; }
}

internal sealed record AccessToken(string Token, DateTime ExpiresAt);

/// <summary>
/// Strategy: kênh gửi OTP (Console khi dev, Email SMTP, sau này SMS Firebase/Zalo ZNS).
/// Handler không biết OTP được gửi bằng cách nào.
/// </summary>
internal interface IOtpSender
{
    string Channel { get; }

    Task SendAsync(OtpMessage message, CancellationToken cancellationToken);
}

internal sealed record OtpMessage(string Email, string Phone, string Code, OtpPurpose Purpose, DateTime ExpiresAt);

internal sealed class OtpOptions
{
    public const string SectionName = "Otp";

    /// <summary>Kênh gửi: "Console" (log ra màn hình API) hoặc "Email".</summary>
    public string Channel { get; init; } = "Console";

    public int ExpiryMinutes { get; init; } = 5;

    public int ResendCooldownSeconds { get; init; } = 60;

    /// <summary>CHỈ dùng khi dev/demo: trả mã OTP trong response để test không cần email thật.</summary>
    public bool ExposeInResponse { get; init; }
}
