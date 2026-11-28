using TutorMatch.Modules.Identity.Domain;

namespace TutorMatch.UnitTests.Modules;

/// <summary>Quy tắc nghiệp vụ của Aggregate Account / OtpCode / RefreshToken (không cần DB).</summary>
public class IdentityDomainTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

    private static Account NewAccount(AccountRole role = AccountRole.Student) =>
        Account.Register(" User@Example.COM ", "0905123456", "hash", role, "Nguyễn Văn A");

    [Fact]
    public void Register_NormalizesEmail_StartsPending_AndRaisesEvent()
    {
        var account = NewAccount();

        account.Email.ShouldBe("user@example.com");
        account.Status.ShouldBe(AccountStatus.Pending);
        account.DomainEvents.Single().ShouldBeOfType<AccountRegisteredDomainEvent>().FullName.ShouldBe("Nguyễn Văn A");
    }

    [Fact]
    public void PendingAccount_CannotLogin_UntilEmailVerified()
    {
        var account = NewAccount();

        account.EnsureCanLogin(Now).Error.Code.ShouldBe("Auth.NotVerified");

        account.VerifyEmail();

        account.Status.ShouldBe(AccountStatus.Active);
        account.EnsureCanLogin(Now).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void FiveFailedLogins_LockAccountForFiveMinutes()
    {
        var account = NewAccount();
        account.VerifyEmail();

        for (var i = 0; i < Account.MaxFailedLogins; i++) account.RecordFailedLogin(Now);

        account.EnsureCanLogin(Now.AddMinutes(1)).Error.Code.ShouldBe("Auth.LockedOut");
        account.EnsureCanLogin(Now.AddMinutes(6)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void SuccessfulLogin_ResetsFailedCounter()
    {
        var account = NewAccount();
        account.RecordFailedLogin(Now);
        account.RecordFailedLogin(Now);

        account.RecordSuccessfulLogin(Now);

        account.FailedLoginCount.ShouldBe(0);
        account.LastLoginAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData("Banned")]
    [InlineData("Disabled")]
    public void AdminAccount_CannotBeLocked(string status)
    {
        var admin = Account.CreateByAdmin("admin@x.vn", "0900000009", "hash", AccountRole.Admin, "Admin");

        admin.ChangeStatus(Enum.Parse<AccountStatus>(status)).Error.Code.ShouldBe("Auth.CannotLockAdmin");
        admin.Status.ShouldBe(AccountStatus.Active);
    }

    [Fact]
    public void Otp_WrongCode_CountsAttempts_ThenExpires()
    {
        var otp = OtpCode.Issue(1, "RIGHT", OtpPurpose.VerifyAccount, Now, TimeSpan.FromMinutes(5));

        for (var i = 1; i < OtpCode.MaxAttempts; i++)
            otp.Verify("WRONG", Now).Error.Code.ShouldBe("Auth.OtpInvalid");

        otp.Verify("WRONG", Now).Error.Code.ShouldBe("Auth.OtpExpired");
        otp.Verify("RIGHT", Now).IsFailure.ShouldBeTrue("Sai quá số lần thì mã đúng cũng không dùng được nữa");
    }

    [Fact]
    public void Otp_CannotBeUsedTwice_OrAfterExpiry()
    {
        var otp = OtpCode.Issue(1, "CODE", OtpPurpose.VerifyAccount, Now, TimeSpan.FromMinutes(5));

        otp.Verify("CODE", Now.AddMinutes(6)).Error.Code.ShouldBe("Auth.OtpExpired");
        otp.Verify("CODE", Now).IsSuccess.ShouldBeTrue();
        otp.Verify("CODE", Now).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void RefreshToken_Revoke_KeepsFirstReplacement()
    {
        var token = RefreshToken.Issue(1, "OLD", Now, TimeSpan.FromDays(7));

        token.IsActive(Now).ShouldBeTrue();
        token.Revoke(Now, "NEW");
        token.Revoke(Now.AddMinutes(1), "OTHER");

        token.IsActive(Now).ShouldBeFalse();
        token.ReplacedByTokenHash.ShouldBe("NEW");
    }
}
