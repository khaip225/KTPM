using TutorMatch.SharedKernel.Events;
using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Identity.Domain;

internal enum AccountStatus
{
    Pending,
    Active,
    Disabled,
    Banned,
}

internal enum AccountRole
{
    Admin,
    Tutor,
    Student,
}

internal enum LoginProvider
{
    Local,
    Google,
    Facebook,
}

/// <summary>
/// Tài khoản đăng nhập (bảng accounts). Aggregate Root của module Identity.
/// Mọi thay đổi trạng thái đi qua method của aggregate để luôn giữ đúng quy tắc nghiệp vụ.
/// </summary>
internal sealed class Account : AggregateRoot, IAuditable, ISoftDeletable
{
    public const int MaxFailedLogins = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(5);

    private Account()
    {
    }

    public string Email { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public LoginProvider LoginProvider { get; private set; } = LoginProvider.Local;

    public AccountStatus Status { get; private set; } = AccountStatus.Pending;

    public AccountRole Role { get; private set; }

    public bool EmailVerified { get; private set; }

    public bool PhoneVerified { get; private set; }

    public DateTime? LastLoginAt { get; private set; }

    /// <summary>Chống dò mật khẩu: đếm số lần sai liên tiếp.</summary>
    public int FailedLoginCount { get; private set; }

    public DateTime? LockoutEndAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    /// <summary>FR-AUTH-01: tự đăng ký → trạng thái PENDING cho tới khi xác thực OTP.</summary>
    public static Account Register(string email, string phone, string passwordHash, AccountRole role, string fullName)
    {
        var account = new Account
        {
            Email = NormalizeEmail(email),
            Phone = phone.Trim(),
            PasswordHash = passwordHash,
            Role = role,
            Status = AccountStatus.Pending,
        };
        account.Raise(new AccountRegisteredDomainEvent(account, fullName.Trim()));
        return account;
    }

    /// <summary>Admin tạo tài khoản: kích hoạt ngay, coi như đã xác thực email.</summary>
    public static Account CreateByAdmin(string email, string phone, string passwordHash, AccountRole role, string fullName)
    {
        var account = Register(email, phone, passwordHash, role, fullName);
        account.EmailVerified = true;
        account.Status = AccountStatus.Active;
        return account;
    }

    /// <summary>FR-AUTH-02: xác thực OTP thành công.</summary>
    public void VerifyEmail()
    {
        EmailVerified = true;
        if (Status == AccountStatus.Pending) SetStatus(AccountStatus.Active);
    }

    /// <summary>Kiểm tra có được đăng nhập không (không kiểm tra mật khẩu — việc của handler).</summary>
    public Result EnsureCanLogin(DateTime now)
    {
        if (LockoutEndAt is { } end && end > now)
            return IdentityErrors.LockedOut(end);

        return Status switch
        {
            AccountStatus.Pending => IdentityErrors.NotVerified,
            AccountStatus.Disabled => IdentityErrors.Disabled,
            AccountStatus.Banned => IdentityErrors.Banned,
            _ => Result.Success(),
        };
    }

    public void RecordFailedLogin(DateTime now)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= MaxFailedLogins)
        {
            LockoutEndAt = now.Add(LockoutDuration);
            FailedLoginCount = 0;
        }
    }

    public void RecordSuccessfulLogin(DateTime now)
    {
        FailedLoginCount = 0;
        LockoutEndAt = null;
        LastLoginAt = now;
    }

    public void ChangePassword(string newPasswordHash) => PasswordHash = newPasswordHash;

    /// <summary>Admin đổi trạng thái (khoá / mở khoá / cấm).</summary>
    public Result ChangeStatus(AccountStatus status)
    {
        if (Role == AccountRole.Admin && status is AccountStatus.Banned or AccountStatus.Disabled)
            return IdentityErrors.CannotLockAdmin;

        SetStatus(status);
        return Result.Success();
    }

    /// <summary>Gọi trước khi repository.Remove (soft delete).</summary>
    public Result MarkDeleted()
    {
        if (Role == AccountRole.Admin) return IdentityErrors.CannotLockAdmin;

        Status = AccountStatus.Disabled;
        Raise(new AccountDeletedDomainEvent(Id));
        return Result.Success();
    }

    private void SetStatus(AccountStatus status)
    {
        if (Status == status) return;
        Status = status;
        Raise(new AccountStatusChangedDomainEvent(Id, status));
    }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}

/// <summary>Mang theo tham chiếu Account vì Id chỉ có sau khi lưu (event được phát sau SaveChanges).</summary>
internal sealed record AccountRegisteredDomainEvent(Account Account, string FullName) : DomainEvent;

internal sealed record AccountStatusChangedDomainEvent(long AccountId, AccountStatus Status) : DomainEvent;

internal sealed record AccountDeletedDomainEvent(long AccountId) : DomainEvent;
