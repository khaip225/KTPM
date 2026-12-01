using Microsoft.Extensions.Logging;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Identity.Contracts;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.Modules.Profiles.Domain;

namespace TutorMatch.Modules.Profiles.Application.Events;

/// <summary>
/// Lắng nghe Identity: tài khoản mới → tạo hồ sơ users + hồ sơ theo vai trò.
/// Idempotent (chạy lại không tạo trùng) vì event có thể được phát lại.
/// </summary>
internal sealed class AccountRegisteredHandler(
    ProfileProvisioner provisioner, ILogger<AccountRegisteredHandler> logger)
    : IIntegrationEventHandler<AccountRegisteredIntegrationEvent>
{
    public async Task Handle(AccountRegisteredIntegrationEvent e, CancellationToken cancellationToken)
    {
        await provisioner.EnsureAsync(e.AccountId, e.Email, e.Phone, e.FullName, e.Role, e.Status, cancellationToken);
        logger.LogInformation("Đã tạo hồ sơ cho tài khoản #{AccountId} ({Role})", e.AccountId, e.Role);
    }
}

internal sealed class AccountStatusChangedHandler(IUserProfileRepository users, IProfilesUnitOfWork unitOfWork)
    : IIntegrationEventHandler<AccountStatusChangedIntegrationEvent>
{
    public async Task Handle(AccountStatusChangedIntegrationEvent e, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(e.AccountId, cancellationToken);
        if (user is null) return;

        user.SyncAccountStatus(e.Status);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class AccountDeletedHandler(IUserProfileRepository users, IProfilesUnitOfWork unitOfWork)
    : IIntegrationEventHandler<AccountDeletedIntegrationEvent>
{
    public async Task Handle(AccountDeletedIntegrationEvent e, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(e.AccountId, cancellationToken);
        if (user is null) return;

        user.SyncAccountStatus(AccountStatuses.Disabled);
        users.Remove(user); // soft delete
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>FR-RATE-03/04: Reviews tính lại điểm → cập nhật hồ sơ gia sư (dùng cho xếp hạng & badge).</summary>
internal sealed class TutorRatingChangedHandler(ITutorProfileRepository tutors, IProfilesUnitOfWork unitOfWork)
    : IIntegrationEventHandler<TutorMatch.Modules.Reviews.Contracts.TutorRatingChangedIntegrationEvent>
{
    public async Task Handle(TutorMatch.Modules.Reviews.Contracts.TutorRatingChangedIntegrationEvent e, CancellationToken cancellationToken)
    {
        var tutor = await tutors.GetByUserIdAsync(e.TutorUserId, cancellationToken);
        if (tutor is null) return;
        tutor.UpdateRatingStats(e.RatingAvg, e.TotalReviews);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Admin từ chối phần giới thiệu bị giữ lại → xoá bio.</summary>
internal sealed class BioModerationDecidedHandler(IUserProfileRepository users, IProfilesUnitOfWork unitOfWork)
    : IIntegrationEventHandler<TutorMatch.Modules.Moderation.Contracts.ModerationDecidedIntegrationEvent>
{
    public async Task Handle(TutorMatch.Modules.Moderation.Contracts.ModerationDecidedIntegrationEvent e, CancellationToken cancellationToken)
    {
        if (e.TargetType != TutorMatch.Modules.Moderation.Contracts.ModerationTargets.Bio || e.Approved) return;
        var user = await users.GetByIdAsync(e.TargetId, cancellationToken);
        if (user is null) return;
        user.UpdatePersonalInfo(user.FullName, user.Gender, user.BirthDate, user.Address, user.Latitude, user.Longitude, null);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Domain event (KYC đã duyệt/từ chối) → Integration event cho module khác (Notification...).</summary>
internal sealed class TutorKycReviewedHandler(IEventBus eventBus) : IDomainEventHandler<TutorKycReviewedDomainEvent>
{
    public Task Handle(TutorKycReviewedDomainEvent e, CancellationToken cancellationToken) =>
        e.Approved
            ? eventBus.PublishAsync(new TutorKycApprovedIntegrationEvent(e.TutorUserId), cancellationToken)
            : eventBus.PublishAsync(new TutorKycRejectedIntegrationEvent(e.TutorUserId, e.Reason ?? string.Empty), cancellationToken);
}

/// <summary>Tạo hồ sơ (nếu chưa có) — dùng chung cho event handler và cơ chế tự phục hồi ở GET /me.</summary>
internal sealed class ProfileProvisioner(
    IUserProfileRepository users,
    ITutorProfileRepository tutors,
    IStudentProfileRepository students,
    IAdminProfileRepository admins,
    IDateTimeProvider clock,
    IProfilesUnitOfWork unitOfWork)
{
    public async Task EnsureAsync(
        long accountId, string email, string phone, string fullName, string role, string status, CancellationToken cancellationToken)
    {
        if (!await users.ExistsAsync(accountId, cancellationToken))
            users.Add(UserProfile.Create(accountId, email, phone, fullName, role, status));

        switch (role)
        {
            case Roles.Tutor when await tutors.GetByUserIdAsync(accountId, cancellationToken) is null:
                tutors.Add(TutorProfile.CreateFor(accountId));
                break;
            case Roles.Student when await students.GetByUserIdAsync(accountId, cancellationToken) is null:
                students.Add(StudentProfile.CreateFor(accountId));
                break;
            case Roles.Admin when !await admins.ExistsForUserAsync(accountId, cancellationToken):
                admins.Add(AdminProfile.CreateFor(accountId, clock.UtcNow));
                break;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
