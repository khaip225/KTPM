using FluentValidation;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Identity.Domain;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Identity.Application.Auth;

// =====================================================================
// FR-AUTH-01 — Đăng ký (Email + SĐT), chọn vai trò Gia sư / Học viên
// =====================================================================
internal sealed record RegisterCommand(string FullName, string Email, string Phone, string Password, string Role)
    : ICommand<OtpIssuedResponse>;

internal sealed class RegisterValidator : AbstractValidator<RegisterCommand>
{
    public RegisterValidator()
    {
        RuleFor(c => c.FullName).ValidFullName();
        RuleFor(c => c.Email).ValidEmail();
        RuleFor(c => c.Phone).ValidPhone();
        RuleFor(c => c.Password).ValidPassword();
        RuleFor(c => c.Role)
            .Must(r => string.Equals(r, Roles.Tutor, StringComparison.OrdinalIgnoreCase)
                       || string.Equals(r, Roles.Student, StringComparison.OrdinalIgnoreCase))
            .WithMessage("Vai trò chỉ được chọn TUTOR (Gia sư) hoặc STUDENT (Học viên/Phụ huynh).");
    }
}

internal sealed class RegisterHandler(
    IAccountRepository accounts,
    IPasswordHasher passwordHasher,
    OtpIssuer otpIssuer,
    IIdentityUnitOfWork unitOfWork) : ICommandHandler<RegisterCommand, OtpIssuedResponse>
{
    public async Task<Result<OtpIssuedResponse>> Handle(RegisterCommand command, CancellationToken cancellationToken)
    {
        if (await accounts.EmailExistsAsync(Account.NormalizeEmail(command.Email), cancellationToken))
            return IdentityErrors.EmailTaken;
        if (await accounts.PhoneExistsAsync(command.Phone.Trim(), cancellationToken))
            return IdentityErrors.PhoneTaken;

        var role = Enum.Parse<AccountRole>(command.Role, ignoreCase: true);
        var account = Account.Register(command.Email, command.Phone, passwordHasher.Hash(command.Password), role, command.FullName);
        accounts.Add(account);
        // Lưu trước để có Id; domain event AccountRegistered → Profiles tạo hồ sơ.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var otp = await otpIssuer.IssueAsync(account, OtpPurpose.VerifyAccount, enforceCooldown: false, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await otpIssuer.SendAsync(account, otp.Value.Code, OtpPurpose.VerifyAccount, otp.Value.ExpiresAt, cancellationToken);

        return otpIssuer.ToResponse(account, otp.Value.Code, otp.Value.ExpiresAt);
    }
}

// =====================================================================
// FR-AUTH-02 — Xác thực OTP → kích hoạt tài khoản và đăng nhập luôn
// =====================================================================
internal sealed record VerifyOtpCommand(string Email, string Code) : ICommand<AuthResponse>;

internal sealed class VerifyOtpValidator : AbstractValidator<VerifyOtpCommand>
{
    public VerifyOtpValidator()
    {
        RuleFor(c => c.Email).ValidEmail();
        RuleFor(c => c.Code).NotEmpty().Matches("^[0-9]{6}$").WithMessage("Mã OTP gồm 6 chữ số.");
    }
}

internal sealed class VerifyOtpHandler(
    IAccountRepository accounts,
    IOtpCodeRepository otpCodes,
    ITokenService tokens,
    AuthSessionFactory sessions,
    IDateTimeProvider clock,
    IIdentityUnitOfWork unitOfWork) : ICommandHandler<VerifyOtpCommand, AuthResponse>
{
    public async Task<Result<AuthResponse>> Handle(VerifyOtpCommand command, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByEmailAsync(Account.NormalizeEmail(command.Email), cancellationToken);
        if (account is null) return IdentityErrors.AccountNotFound;
        if (account.EmailVerified) return IdentityErrors.AlreadyVerified;

        var now = clock.UtcNow;
        var otp = await otpCodes.GetLatestAsync(account.Id, OtpPurpose.VerifyAccount, cancellationToken);
        if (otp is null) return IdentityErrors.OtpExpired;

        var verification = otp.Verify(tokens.HashSecret(command.Code.Trim()), now);
        if (verification.IsFailure)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken); // lưu số lần thử sai
            return verification.Error;
        }

        account.VerifyEmail();
        account.RecordSuccessfulLogin(now);
        var response = sessions.Create(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return response;
    }
}

// ---------- Gửi lại OTP ----------
internal sealed record ResendOtpCommand(string Email) : ICommand<OtpIssuedResponse>;

internal sealed class ResendOtpValidator : AbstractValidator<ResendOtpCommand>
{
    public ResendOtpValidator() => RuleFor(c => c.Email).ValidEmail();
}

internal sealed class ResendOtpHandler(IAccountRepository accounts, OtpIssuer otpIssuer, IIdentityUnitOfWork unitOfWork)
    : ICommandHandler<ResendOtpCommand, OtpIssuedResponse>
{
    public async Task<Result<OtpIssuedResponse>> Handle(ResendOtpCommand command, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByEmailAsync(Account.NormalizeEmail(command.Email), cancellationToken);
        if (account is null) return IdentityErrors.AccountNotFound;
        if (account.EmailVerified) return IdentityErrors.AlreadyVerified;

        var otp = await otpIssuer.IssueAsync(account, OtpPurpose.VerifyAccount, enforceCooldown: true, cancellationToken);
        if (otp.IsFailure) return otp.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await otpIssuer.SendAsync(account, otp.Value.Code, OtpPurpose.VerifyAccount, otp.Value.ExpiresAt, cancellationToken);
        return otpIssuer.ToResponse(account, otp.Value.Code, otp.Value.ExpiresAt);
    }
}

// =====================================================================
// FR-AUTH-03 — Đăng nhập Email/SĐT + mật khẩu
// =====================================================================
internal sealed record LoginCommand(string Identifier, string Password) : ICommand<AuthResponse>;

internal sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(c => c.Identifier).NotEmpty().WithMessage("Nhập email hoặc số điện thoại.");
        RuleFor(c => c.Password).NotEmpty().WithMessage("Nhập mật khẩu.");
    }
}

internal sealed class LoginHandler(
    IAccountRepository accounts,
    IPasswordHasher passwordHasher,
    AuthSessionFactory sessions,
    IDateTimeProvider clock,
    IIdentityUnitOfWork unitOfWork) : ICommandHandler<LoginCommand, AuthResponse>
{
    public async Task<Result<AuthResponse>> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByIdentifierAsync(command.Identifier.Trim(), cancellationToken);
        // Không tiết lộ email có tồn tại hay không.
        if (account is null) return IdentityErrors.InvalidCredentials;

        var now = clock.UtcNow;
        if (account.LockoutEndAt > now) return IdentityErrors.LockedOut(account.LockoutEndAt!.Value);

        if (!passwordHasher.Verify(command.Password, account.PasswordHash))
        {
            account.RecordFailedLogin(now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return IdentityErrors.InvalidCredentials;
        }

        var canLogin = account.EnsureCanLogin(now);
        if (canLogin.IsFailure) return canLogin.Error;

        account.RecordSuccessfulLogin(now);
        var response = sessions.Create(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return response;
    }
}

// ---------- Làm mới phiên (refresh token rotation) ----------
internal sealed record RefreshSessionCommand(string RefreshToken) : ICommand<AuthResponse>;

internal sealed class RefreshSessionHandler(
    IRefreshTokenRepository refreshTokens,
    IAccountRepository accounts,
    ITokenService tokens,
    AuthSessionFactory sessions,
    IDateTimeProvider clock,
    IIdentityUnitOfWork unitOfWork) : ICommandHandler<RefreshSessionCommand, AuthResponse>
{
    public async Task<Result<AuthResponse>> Handle(RefreshSessionCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken)) return IdentityErrors.InvalidRefreshToken;

        var now = clock.UtcNow;
        var stored = await refreshTokens.GetByHashAsync(tokens.HashSecret(command.RefreshToken), cancellationToken);
        if (stored is null) return IdentityErrors.InvalidRefreshToken;

        if (!stored.IsActive(now))
        {
            // Token đã thu hồi bị dùng lại → có thể bị lộ: thu hồi mọi phiên của tài khoản.
            if (stored.RevokedAt is not null)
            {
                foreach (var token in await refreshTokens.GetActiveForAccountAsync(stored.AccountId, now, cancellationToken))
                    token.Revoke(now);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return IdentityErrors.InvalidRefreshToken;
        }

        var account = await accounts.GetByIdAsync(stored.AccountId, cancellationToken);
        if (account is null) return IdentityErrors.InvalidRefreshToken;

        var canLogin = account.EnsureCanLogin(now);
        if (canLogin.IsFailure)
        {
            stored.Revoke(now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return canLogin.Error;
        }

        var response = sessions.Create(account);
        stored.Revoke(now, tokens.HashSecret(response.RefreshToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return response;
    }
}

// ---------- Đăng xuất ----------
internal sealed record LogoutCommand(string RefreshToken) : ICommand;

internal sealed class LogoutHandler(
    IRefreshTokenRepository refreshTokens, ITokenService tokens, IDateTimeProvider clock, IIdentityUnitOfWork unitOfWork)
    : ICommandHandler<LogoutCommand>
{
    public async Task<Result> Handle(LogoutCommand command, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            var stored = await refreshTokens.GetByHashAsync(tokens.HashSecret(command.RefreshToken), cancellationToken);
            stored?.Revoke(clock.UtcNow);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}

// ---------- Đổi mật khẩu ----------
internal sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : ICommand;

internal sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator()
    {
        RuleFor(c => c.CurrentPassword).NotEmpty().WithMessage("Nhập mật khẩu hiện tại.");
        RuleFor(c => c.NewPassword).ValidPassword()
            .NotEqual(c => c.CurrentPassword).WithMessage("Mật khẩu mới phải khác mật khẩu hiện tại.");
    }
}

internal sealed class ChangePasswordHandler(
    ICurrentUser currentUser,
    IAccountRepository accounts,
    IRefreshTokenRepository refreshTokens,
    IPasswordHasher passwordHasher,
    IDateTimeProvider clock,
    IIdentityUnitOfWork unitOfWork) : ICommandHandler<ChangePasswordCommand>
{
    public async Task<Result> Handle(ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var account = currentUser.UserId is { } id ? await accounts.GetByIdAsync(id, cancellationToken) : null;
        if (account is null) return IdentityErrors.AccountNotFound;

        if (!passwordHasher.Verify(command.CurrentPassword, account.PasswordHash))
            return IdentityErrors.WrongPassword;

        account.ChangePassword(passwordHasher.Hash(command.NewPassword));
        // Đổi mật khẩu → đăng xuất mọi thiết bị khác.
        foreach (var token in await refreshTokens.GetActiveForAccountAsync(account.Id, clock.UtcNow, cancellationToken))
            token.Revoke(clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>Tạo phiên đăng nhập: access token (JWT) + refresh token (lưu hash vào DB).</summary>
internal sealed class AuthSessionFactory(ITokenService tokens, IRefreshTokenRepository refreshTokens, IDateTimeProvider clock)
{
    public AuthResponse Create(Account account)
    {
        var now = clock.UtcNow;
        var access = tokens.CreateAccessToken(account);
        var refresh = tokens.GenerateRefreshToken();
        var stored = RefreshToken.Issue(account.Id, tokens.HashSecret(refresh), now, tokens.RefreshTokenLifetime);
        refreshTokens.Add(stored);

        return new AuthResponse(access.Token, access.ExpiresAt, refresh, stored.ExpiresAt, AccountDto.From(account));
    }
}
