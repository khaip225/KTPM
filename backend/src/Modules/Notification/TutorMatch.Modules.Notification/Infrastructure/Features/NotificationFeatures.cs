using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Notification.Contracts;
using TutorMatch.Modules.Notification.Domain;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.SharedKernel.Paging;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Notification.Infrastructure.Features;

// ------------------------- Thông báo của tôi (UC11.3–UC11.5) -------------------------
internal sealed record MyNotificationsResult(IReadOnlyList<NotificationDto> Items, int Total, int Unread, int Page, int PageSize);

internal sealed record GetMyNotificationsQuery(bool UnreadOnly, int Page, int PageSize) : IQuery<MyNotificationsResult>;

internal sealed class GetMyNotificationsHandler(NotificationDbContext db, ICurrentUser currentUser)
    : IQueryHandler<GetMyNotificationsQuery, MyNotificationsResult>
{
    public async Task<Result<MyNotificationsResult>> Handle(GetMyNotificationsQuery q, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId!.Value;
        var page = new PageRequest(q.Page, q.PageSize);
        var mine = db.Notifications.AsNoTracking().Where(n => n.ReceiverUserId == userId);
        var filtered = q.UnreadOnly ? mine.Where(n => !n.IsRead) : mine;

        var items = await filtered.OrderByDescending(n => n.CreatedAt).Skip(page.Skip).Take(page.PageSize)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Content, n.Type, n.Link, n.IsRead, n.CreatedAt))
            .ToListAsync(cancellationToken);

        return new MyNotificationsResult(items, await filtered.CountAsync(cancellationToken),
            await mine.CountAsync(n => !n.IsRead, cancellationToken), page.Page, page.PageSize);
    }
}

internal sealed record MarkNotificationsReadCommand(long? NotificationId) : ICommand;

internal sealed class MarkNotificationsReadHandler(NotificationDbContext db, ICurrentUser currentUser, IDateTimeProvider clock)
    : ICommandHandler<MarkNotificationsReadCommand>
{
    public async Task<Result> Handle(MarkNotificationsReadCommand c, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId!.Value;
        var query = db.Notifications.Where(n => n.ReceiverUserId == userId && !n.IsRead);
        if (c.NotificationId is { } id) query = query.Where(n => n.Id == id);

        foreach (var n in await query.ToListAsync(cancellationToken)) n.MarkRead(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ------------------------- Thông báo hàng loạt (FR-NOTI-02, FR-NOTI-03) -------------------------
internal sealed record CampaignDto(
    long Id, string Title, string Content, string Audience, long? ClassId, int TotalRecipients, int ReadCount, DateTime CreatedAt);

internal sealed record SendCampaignCommand(string Title, string Content, string Audience, long? ClassId) : ICommand<CampaignDto>;

internal sealed class SendCampaignValidator : AbstractValidator<SendCampaignCommand>
{
    public SendCampaignValidator()
    {
        RuleFor(c => c.Title).NotEmpty().WithMessage("Nhập tiêu đề.").MaximumLength(255);
        RuleFor(c => c.Content).NotEmpty().WithMessage("Nhập nội dung.").MaximumLength(2000);
        RuleFor(c => c.Audience).IsEnumName(typeof(CampaignAudience), caseSensitive: false)
            .WithMessage("Đối tượng: All, Tutors, Students hoặc Class.");
        RuleFor(c => c.ClassId).NotNull().When(c => string.Equals(c.Audience, "Class", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Chọn lớp cần gửi.");
    }
}

internal sealed class SendCampaignHandler(
    NotificationDbContext db,
    NotificationDispatcher dispatcher,
    ICurrentUser currentUser,
    IProfilesModuleApi profiles,
    IClassroomModuleApi classroom,
    IDateTimeProvider clock) : ICommandHandler<SendCampaignCommand, CampaignDto>
{
    public async Task<Result<CampaignDto>> Handle(SendCampaignCommand c, CancellationToken cancellationToken)
    {
        var senderId = currentUser.UserId!.Value;
        var audience = Enum.Parse<CampaignAudience>(c.Audience, true);
        var isAdmin = currentUser.IsInRole(Roles.Admin);

        IReadOnlyList<long> recipients;
        if (audience == CampaignAudience.Class)
        {
            // FR-NOTI-03: gia sư chỉ được gửi cho học sinh của lớp mình.
            var cls = await classroom.GetClassAsync(c.ClassId!.Value, cancellationToken);
            if (cls is null || (!isAdmin && cls.TutorUserId != senderId))
                return Error.Forbidden("Notification.NotYourClass", "Bạn chỉ được gửi thông báo cho lớp của mình.");
            recipients = [cls.StudentUserId];
        }
        else
        {
            if (!isAdmin) return Error.Forbidden("Notification.AdminOnly", "Chỉ quản trị viên được gửi thông báo toàn hệ thống.");
            recipients = audience switch
            {
                CampaignAudience.Tutors => await profiles.GetActiveUserIdsAsync(Roles.Tutor, cancellationToken),
                CampaignAudience.Students => await profiles.GetActiveUserIdsAsync(Roles.Student, cancellationToken),
                _ => (await profiles.GetActiveUserIdsAsync(Roles.Tutor, cancellationToken))
                    .Concat(await profiles.GetActiveUserIdsAsync(Roles.Student, cancellationToken)).ToList(),
            };
        }

        var campaign = NotificationCampaign.Start(senderId, c.Title.Trim(), c.Content.Trim(), audience, c.ClassId, clock.UtcNow);
        db.Campaigns.Add(campaign);
        await db.SaveChangesAsync(cancellationToken);

        var sent = await dispatcher.SendAsync(
            new NotificationRequest(recipients, campaign.Title, campaign.Content, NotificationTypes.System, "notifications", senderId),
            campaign.Id, cancellationToken);
        campaign.SetRecipients(sent);
        await db.SaveChangesAsync(cancellationToken);

        return new CampaignDto(campaign.Id, campaign.Title, campaign.Content, audience.ToString(), c.ClassId, sent, 0, campaign.CreatedAt);
    }
}

internal sealed record GetCampaignsQuery : IQuery<IReadOnlyList<CampaignDto>>;

internal sealed class GetCampaignsHandler(NotificationDbContext db) : IQueryHandler<GetCampaignsQuery, IReadOnlyList<CampaignDto>>
{
    public async Task<Result<IReadOnlyList<CampaignDto>>> Handle(GetCampaignsQuery q, CancellationToken cancellationToken)
    {
        var campaigns = await db.Campaigns.AsNoTracking().OrderByDescending(c => c.CreatedAt).Take(100).ToListAsync(cancellationToken);
        var ids = campaigns.Select(c => (long?)c.Id).ToList();
        var reads = await db.Notifications.AsNoTracking().Where(n => ids.Contains(n.CampaignId) && n.IsRead)
            .GroupBy(n => n.CampaignId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key!.Value, x => x.Count, cancellationToken);

        IReadOnlyList<CampaignDto> result = campaigns.Select(c => new CampaignDto(
            c.Id, c.Title, c.Content, c.Audience.ToString(), c.ClassId, c.TotalRecipients, reads.GetValueOrDefault(c.Id), c.CreatedAt)).ToList();
        return Result.Success(result);
    }
}
