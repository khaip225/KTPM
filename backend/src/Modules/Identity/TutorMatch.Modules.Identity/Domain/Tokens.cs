using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Identity.Domain;

internal enum OtpPurpose
{
    VerifyAccount,
    ResetPassword,
}

/// <summary>Mã OTP (FR-AUTH-02). Chỉ lưu hash của mã, không lưu mã gốc.</summary>
internal sealed class OtpCode : AggregateRoot
{
    public const int MaxAttempts = 5;

    private OtpCode()
    {
    }

    public long AccountId { get; private set; }

    public string CodeHash { get; private set; } = string.Empty;

    public OtpPurpose Purpose { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public int Attempts { get; private set; }

    public DateTime? ConsumedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static OtpCode Issue(long accountId, string codeHash, OtpPurpose purpose, DateTime now, TimeSpan lifetime) => new()
    {
        AccountId = accountId,
        CodeHash = codeHash,
        Purpose = purpose,
        CreatedAt = now,
        ExpiresAt = now.Add(lifetime),
    };

    public bool IsUsable(DateTime now) => ConsumedAt is null && ExpiresAt > now && Attempts < MaxAttempts;

    /// <summary>So khớp mã: sai quá số lần cho phép thì mã bị vô hiệu.</summary>
    public Result Verify(string codeHash, DateTime now)
    {
        if (!IsUsable(now)) return IdentityErrors.OtpExpired;

        if (!string.Equals(CodeHash, codeHash, StringComparison.Ordinal))
        {
            Attempts++;
            return Attempts >= MaxAttempts ? IdentityErrors.OtpExpired : IdentityErrors.OtpInvalid(MaxAttempts - Attempts);
        }

        ConsumedAt = now;
        return Result.Success();
    }

    public void Invalidate(DateTime now) => ConsumedAt ??= now;
}

/// <summary>
/// Refresh token (lưu hash). Dùng cơ chế xoay vòng (rotation): mỗi lần refresh cấp token mới,
/// token cũ bị thu hồi. Nếu token đã thu hồi bị dùng lại → nghi bị đánh cắp → thu hồi toàn bộ phiên.
/// </summary>
internal sealed class RefreshToken : AggregateRoot
{
    private RefreshToken()
    {
    }

    public long AccountId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTime ExpiresAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? RevokedAt { get; private set; }

    public string? ReplacedByTokenHash { get; private set; }

    public static RefreshToken Issue(long accountId, string tokenHash, DateTime now, TimeSpan lifetime) => new()
    {
        AccountId = accountId,
        TokenHash = tokenHash,
        CreatedAt = now,
        ExpiresAt = now.Add(lifetime),
    };

    public bool IsActive(DateTime now) => RevokedAt is null && ExpiresAt > now;

    public void Revoke(DateTime now, string? replacedByTokenHash = null)
    {
        RevokedAt ??= now;
        ReplacedByTokenHash ??= replacedByTokenHash;
    }
}

internal static class IdentityErrors
{
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("Auth.InvalidCredentials", "Email/số điện thoại hoặc mật khẩu không đúng.");

    public static readonly Error NotVerified =
        Error.Forbidden("Auth.NotVerified", "Tài khoản chưa xác thực OTP. Vui lòng nhập mã OTP đã gửi tới email.");

    public static readonly Error Disabled = Error.Forbidden("Auth.Disabled", "Tài khoản đã bị vô hiệu hoá.");

    public static readonly Error Banned = Error.Forbidden("Auth.Banned", "Tài khoản đã bị cấm do vi phạm chính sách.");

    public static Error LockedOut(DateTime until) =>
        Error.Forbidden("Auth.LockedOut", $"Đăng nhập sai quá nhiều lần. Thử lại sau {until.ToLocalTime():HH:mm}.");

    public static readonly Error EmailTaken = Error.Conflict("Auth.EmailTaken", "Email đã được sử dụng.");

    public static readonly Error PhoneTaken = Error.Conflict("Auth.PhoneTaken", "Số điện thoại đã được sử dụng.");

    public static readonly Error AccountNotFound = Error.NotFound("Auth.AccountNotFound", "Không tìm thấy tài khoản.");

    public static readonly Error AlreadyVerified = Error.Conflict("Auth.AlreadyVerified", "Tài khoản đã được xác thực.");

    public static readonly Error OtpExpired =
        Error.Validation("Auth.OtpExpired", "Mã OTP đã hết hạn hoặc không còn hiệu lực. Vui lòng gửi lại mã mới.");

    public static Error OtpInvalid(int attemptsLeft) =>
        Error.Validation("Auth.OtpInvalid", $"Mã OTP không đúng. Còn {attemptsLeft} lần thử.");

    public static Error OtpCooldown(int seconds) =>
        Error.Conflict("Auth.OtpCooldown", $"Vui lòng đợi {seconds} giây trước khi gửi lại mã.");

    public static readonly Error InvalidRefreshToken =
        Error.Unauthorized("Auth.InvalidRefreshToken", "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.");

    public static readonly Error WrongPassword = Error.Validation("Auth.WrongPassword", "Mật khẩu hiện tại không đúng.");

    public static readonly Error CannotLockAdmin =
        Error.Forbidden("Auth.CannotLockAdmin", "Không thể khoá hoặc xoá tài khoản quản trị viên.");
}
