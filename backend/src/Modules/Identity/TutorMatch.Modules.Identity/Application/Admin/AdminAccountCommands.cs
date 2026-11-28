using System.Security.Cryptography;
using FluentValidation;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Identity.Application.Auth;
using TutorMatch.Modules.Identity.Domain;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Identity.Application.Admin;

// ---------- Admin tạo tài khoản (màn "Thêm người dùng") ----------
internal sealed record CreateAccountByAdminCommand(string FullName, string Email, string Phone, string Role)
    : ICommand<CreatedAccountResponse>;

/// <summary>Mật khẩu tạm chỉ hiển thị MỘT lần cho admin để gửi người dùng.</summary>
internal sealed record CreatedAccountResponse(AccountDto Account, string TemporaryPassword);

internal sealed class CreateAccountByAdminValidator : AbstractValidator<CreateAccountByAdminCommand>
{
    public CreateAccountByAdminValidator()
    {
        RuleFor(c => c.FullName).ValidFullName();
        RuleFor(c => c.Email).ValidEmail();
        RuleFor(c => c.Phone).ValidPhone();
        RuleFor(c => c.Role).IsEnumName(typeof(AccountRole), caseSensitive: false)
            .WithMessage("Vai trò phải là ADMIN, TUTOR hoặc STUDENT.");
    }
}

internal sealed class CreateAccountByAdminHandler(
    IAccountRepository accounts, IPasswordHasher passwordHasher, IIdentityUnitOfWork unitOfWork)
    : ICommandHandler<CreateAccountByAdminCommand, CreatedAccountResponse>
{
    public async Task<Result<CreatedAccountResponse>> Handle(CreateAccountByAdminCommand command, CancellationToken cancellationToken)
    {
        if (await accounts.EmailExistsAsync(Account.NormalizeEmail(command.Email), cancellationToken))
            return IdentityErrors.EmailTaken;
        if (await accounts.PhoneExistsAsync(command.Phone.Trim(), cancellationToken))
            return IdentityErrors.PhoneTaken;

        var temporaryPassword = GenerateTemporaryPassword();
        var account = Account.CreateByAdmin(
            command.Email, command.Phone, passwordHasher.Hash(temporaryPassword),
            Enum.Parse<AccountRole>(command.Role, ignoreCase: true), command.FullName);

        accounts.Add(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new CreatedAccountResponse(AccountDto.From(account), temporaryPassword);
    }

    private static string GenerateTemporaryPassword() =>
        $"Tm{RandomNumberGenerator.GetInt32(100000, 999999)}{(char)RandomNumberGenerator.GetInt32('a', 'z' + 1)}!";
}

// ---------- Admin đổi trạng thái tài khoản ----------
internal sealed record ChangeAccountStatusCommand(long AccountId, string Status) : ICommand<AccountDto>;

internal sealed class ChangeAccountStatusValidator : AbstractValidator<ChangeAccountStatusCommand>
{
    public ChangeAccountStatusValidator() =>
        RuleFor(c => c.Status).IsEnumName(typeof(AccountStatus), caseSensitive: false)
            .WithMessage("Trạng thái phải là Pending, Active, Disabled hoặc Banned.");
}

internal sealed class ChangeAccountStatusHandler(
    IAccountRepository accounts,
    IRefreshTokenRepository refreshTokens,
    IDateTimeProvider clock,
    IIdentityUnitOfWork unitOfWork) : ICommandHandler<ChangeAccountStatusCommand, AccountDto>
{
    public async Task<Result<AccountDto>> Handle(ChangeAccountStatusCommand command, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByIdAsync(command.AccountId, cancellationToken);
        if (account is null) return IdentityErrors.AccountNotFound;

        var status = Enum.Parse<AccountStatus>(command.Status, ignoreCase: true);
        var changed = account.ChangeStatus(status);
        if (changed.IsFailure) return changed.Error;

        // Khoá tài khoản → thu hồi mọi phiên đăng nhập đang mở.
        if (status is AccountStatus.Disabled or AccountStatus.Banned)
        {
            foreach (var token in await refreshTokens.GetActiveForAccountAsync(account.Id, clock.UtcNow, cancellationToken))
                token.Revoke(clock.UtcNow);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return AccountDto.From(account);
    }
}

// ---------- Admin xoá tài khoản (soft delete) ----------
internal sealed record DeleteAccountCommand(long AccountId) : ICommand;

internal sealed class DeleteAccountHandler(
    IAccountRepository accounts,
    IRefreshTokenRepository refreshTokens,
    IDateTimeProvider clock,
    IIdentityUnitOfWork unitOfWork) : ICommandHandler<DeleteAccountCommand>
{
    public async Task<Result> Handle(DeleteAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByIdAsync(command.AccountId, cancellationToken);
        if (account is null) return IdentityErrors.AccountNotFound;

        var marked = account.MarkDeleted();
        if (marked.IsFailure) return marked.Error;

        foreach (var token in await refreshTokens.GetActiveForAccountAsync(account.Id, clock.UtcNow, cancellationToken))
            token.Revoke(clock.UtcNow);

        accounts.Remove(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
