using FluentValidation;
using TutorMatch.Modules.Identity.Domain;

namespace TutorMatch.Modules.Identity.Application.Auth;

internal sealed record AccountDto(long Id, string Email, string Phone, string Role, string Status, bool EmailVerified)
{
    public static AccountDto From(Account account) => new(
        account.Id, account.Email, account.Phone, RoleName(account.Role), account.Status.ToString(), account.EmailVerified);

    /// <summary>Role trả về FE/JWT theo hằng số chung: ADMIN | TUTOR | STUDENT.</summary>
    public static string RoleName(AccountRole role) => role.ToString().ToUpperInvariant();
}

internal sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    AccountDto Account);

internal sealed record OtpIssuedResponse(long AccountId, string Email, string Channel, DateTime ExpiresAt, string? DevOtp);

/// <summary>Quy tắc dữ liệu dùng chung cho đăng ký / đổi mật khẩu / admin tạo tài khoản.</summary>
internal static class CredentialRules
{
    public const string VietnamPhonePattern = @"^(0|\+84)(3|5|7|8|9)\d{8}$";

    public static IRuleBuilderOptions<T, string> ValidPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Mật khẩu không được để trống.")
            .MinimumLength(8).WithMessage("Mật khẩu tối thiểu 8 ký tự.")
            .MaximumLength(100)
            .Matches("[A-Za-z]").WithMessage("Mật khẩu phải có ít nhất 1 chữ cái.")
            .Matches("[0-9]").WithMessage("Mật khẩu phải có ít nhất 1 chữ số.");

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Email không được để trống.")
            .EmailAddress().WithMessage("Email không hợp lệ.")
            .MaximumLength(255);

    public static IRuleBuilderOptions<T, string> ValidPhone<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Số điện thoại không được để trống.")
            .Matches(VietnamPhonePattern).WithMessage("Số điện thoại Việt Nam không hợp lệ (vd. 0905123456).");

    public static IRuleBuilderOptions<T, string> ValidFullName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Họ tên không được để trống.").MaximumLength(255);
}
