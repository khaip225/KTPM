using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Modules.Identity.Application.Auth;
using TutorMatch.Modules.Identity.Contracts;
using TutorMatch.Modules.Identity.Domain;

namespace TutorMatch.Modules.Identity.Application.Events;

/// <summary>
/// Cầu nối Domain Event (nội bộ Identity) → Integration Event (công bố ra ngoài qua Event Bus).
/// Module Profiles lắng nghe để tạo/đồng bộ hồ sơ người dùng — Identity không hề biết Profiles tồn tại.
/// </summary>
internal sealed class AccountRegisteredHandler(IEventBus eventBus) : IDomainEventHandler<AccountRegisteredDomainEvent>
{
    public Task Handle(AccountRegisteredDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        var account = domainEvent.Account;
        return eventBus.PublishAsync(
            new AccountRegisteredIntegrationEvent(
                account.Id, account.Email, account.Phone, domainEvent.FullName,
                AccountDto.RoleName(account.Role), account.Status.ToString()),
            cancellationToken);
    }
}

internal sealed class AccountStatusChangedHandler(IEventBus eventBus) : IDomainEventHandler<AccountStatusChangedDomainEvent>
{
    public Task Handle(AccountStatusChangedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        // Tài khoản mới đăng ký chưa có Id khi event được raise → đã được AccountRegistered xử lý.
        domainEvent.AccountId == 0
            ? Task.CompletedTask
            : eventBus.PublishAsync(
                new AccountStatusChangedIntegrationEvent(domainEvent.AccountId, domainEvent.Status.ToString()),
                cancellationToken);
}

internal sealed class AccountDeletedHandler(IEventBus eventBus) : IDomainEventHandler<AccountDeletedDomainEvent>
{
    public Task Handle(AccountDeletedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        eventBus.PublishAsync(new AccountDeletedIntegrationEvent(domainEvent.AccountId), cancellationToken);
}
