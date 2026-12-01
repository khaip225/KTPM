using Microsoft.EntityFrameworkCore;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Matching.Contracts;
using TutorMatch.Modules.Moderation.Contracts;
using TutorMatch.Modules.Moderation.Domain;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Moderation.Infrastructure.Features;

internal sealed record ModerationItemDto(
    long Id,
    string TargetType,
    long TargetId,
    long AuthorUserId,
    string AuthorName,
    string Content,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<string> Matches,
    string Status,
    string? Note,
    DateTime CreatedAt,
    DateTime? ReviewedAt);

// ------------------------- Nhận nội dung bị giữ lại từ module khác -------------------------
internal sealed class ContentFlaggedHandler(ModerationDbContext db, IDateTimeProvider clock)
    : IIntegrationEventHandler<ContentFlaggedIntegrationEvent>
{
    public async Task Handle(ContentFlaggedIntegrationEvent e, CancellationToken cancellationToken)
    {
        var existing = await db.Items.FirstOrDefaultAsync(
            i => i.TargetType == e.TargetType && i.TargetId == e.TargetId && i.Status == ModerationStatus.Pending, cancellationToken);

        if (existing is not null) existing.Refresh(e.Content, e.Reasons, e.Matches, clock.UtcNow);
        else db.Items.Add(ModerationItem.Flag(e.TargetType, e.TargetId, e.AuthorUserId, e.Content, e.Reasons, e.Matches, clock.UtcNow));

        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Admin duyệt bài ngay ở màn Bài đăng → đóng mục tương ứng trong hàng đợi.</summary>
internal sealed class PostModeratedHandler(ModerationDbContext db, IDateTimeProvider clock)
    : IIntegrationEventHandler<PostModeratedIntegrationEvent>
{
    public async Task Handle(PostModeratedIntegrationEvent e, CancellationToken cancellationToken)
    {
        var items = await db.Items.Where(i => i.TargetType == ModerationTargets.Post && i.TargetId == e.PostId && i.Status == ModerationStatus.Pending)
            .ToListAsync(cancellationToken);
        foreach (var item in items) item.ResolveExternally(e.Approved, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }
}

// ------------------------- Admin: hàng đợi duyệt tay (FR-MOD-04) -------------------------
internal sealed record GetModerationQueueQuery(string? Status, string? TargetType) : IQuery<IReadOnlyList<ModerationItemDto>>;

internal sealed class GetModerationQueueHandler(ModerationDbContext db, IProfilesModuleApi profiles)
    : IQueryHandler<GetModerationQueueQuery, IReadOnlyList<ModerationItemDto>>
{
    public async Task<Result<IReadOnlyList<ModerationItemDto>>> Handle(GetModerationQueueQuery q, CancellationToken cancellationToken)
    {
        var query = db.Items.AsNoTracking();
        if (Enum.TryParse<ModerationStatus>(q.Status, true, out var status)) query = query.Where(i => i.Status == status);
        if (!string.IsNullOrWhiteSpace(q.TargetType)) query = query.Where(i => i.TargetType == q.TargetType);

        var items = await query.OrderBy(i => i.Status).ThenByDescending(i => i.CreatedAt).Take(200).ToListAsync(cancellationToken);
        var authors = await profiles.GetUsersAsync(items.Select(i => i.AuthorUserId).Distinct().ToList(), cancellationToken);

        IReadOnlyList<ModerationItemDto> result = items.Select(i => new ModerationItemDto(
            i.Id, i.TargetType, i.TargetId, i.AuthorUserId, authors.TryGetValue(i.AuthorUserId, out var a) ? a.FullName : $"#{i.AuthorUserId}",
            i.ContentSnapshot, Split(i.Reasons), Split(i.Matches), i.Status.ToString(), i.Note, i.CreatedAt, i.ReviewedAt)).ToList();
        return Result.Success(result);
    }

    private static IReadOnlyList<string> Split(string value) => value.Split('|', StringSplitOptions.RemoveEmptyEntries);
}

internal sealed record DecideModerationCommand(long ItemId, bool Approve, string? Note) : ICommand;

internal sealed class DecideModerationHandler(ModerationDbContext db, ICurrentUser currentUser, IDateTimeProvider clock, IEventBus eventBus)
    : ICommandHandler<DecideModerationCommand>
{
    public async Task<Result> Handle(DecideModerationCommand c, CancellationToken cancellationToken)
    {
        var item = await db.Items.FirstOrDefaultAsync(i => i.Id == c.ItemId, cancellationToken);
        if (item is null) return Error.NotFound("Moderation.NotFound", "Không tìm thấy nội dung cần duyệt.");

        var decided = item.Decide(c.Approve, currentUser.UserId!.Value, c.Note, clock.UtcNow);
        if (decided.IsFailure) return decided;

        await db.SaveChangesAsync(cancellationToken);
        // Module sở hữu nội dung (Matching / Reviews / Profiles) tự áp dụng quyết định.
        await eventBus.PublishAsync(new ModerationDecidedIntegrationEvent(item.TargetType, item.TargetId, item.AuthorUserId, c.Approve, c.Note),
            cancellationToken);
        return Result.Success();
    }
}
