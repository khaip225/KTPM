using Microsoft.Extensions.Logging;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Matching.Contracts;
using TutorMatch.Modules.Matching.Domain;
using TutorMatch.Modules.Moderation.Contracts;
using TutorMatch.Modules.Profiles.Contracts;

namespace TutorMatch.Modules.Matching.Application.Events;

/// <summary>
/// Observer: học viên chấp nhận gia sư (BR-02) → công bố MatchConfirmed để Classroom tạo lớp.
/// Học phí: giá gia sư đề xuất trong đơn → giá học viên mong muốn → học phí niêm yết của gia sư.
/// </summary>
internal sealed class PostMatchedHandler(IEventBus eventBus, IProfilesModuleApi profiles)
    : IDomainEventHandler<PostMatchedDomainEvent>
{
    public async Task Handle(PostMatchedDomainEvent e, CancellationToken cancellationToken)
    {
        var post = e.Post;
        var fee = e.Application.ProposedFee ?? post.PreferredFee
                  ?? (await profiles.GetTutorAsync(e.Application.TutorUserId, cancellationToken))?.TeachingFee ?? 0;

        await eventBus.PublishAsync(new MatchConfirmedIntegrationEvent(
            MatchSources.Post, post.Id, post.StudentUserId, e.Application.TutorUserId, post.SubjectId, fee,
            post.TeachingMode.ToString(), post.Address, post.WantsTrial, post.ScheduleNote), cancellationToken);

        // BR-02: các gia sư còn lại nhận thông báo bị từ chối tự động.
        var rejected = post.Applications
            .Where(a => a.Status == ApplicationStatus.Rejected && a.RespondedAt == post.MatchedAt)
            .Select(a => a.TutorUserId).Distinct().ToList();
        await eventBus.PublishAsync(new PostMatchedIntegrationEvent(
            post.Id, post.Title, post.StudentUserId, e.Application.TutorUserId, rejected), cancellationToken);
    }
}

internal sealed class ClassRequestAcceptedHandler(IEventBus eventBus) : IDomainEventHandler<ClassRequestAcceptedDomainEvent>
{
    public Task Handle(ClassRequestAcceptedDomainEvent e, CancellationToken cancellationToken)
    {
        var r = e.Request;
        return eventBus.PublishAsync(new MatchConfirmedIntegrationEvent(
            MatchSources.Request, r.Id, r.StudentUserId, r.TutorUserId, r.SubjectId, r.ProposedFee,
            r.TeachingMode.ToString(), r.Address, r.IsTrial, r.ProposedSchedule), cancellationToken);
    }
}

/// <summary>Admin quyết định trên hàng đợi kiểm duyệt → duyệt / từ chối bài đăng.</summary>
internal sealed class PostModerationDecidedHandler(IStudentPostRepository posts, IDateTimeProvider clock, IMatchingUnitOfWork unitOfWork)
    : IIntegrationEventHandler<ModerationDecidedIntegrationEvent>
{
    public async Task Handle(ModerationDecidedIntegrationEvent e, CancellationToken cancellationToken)
    {
        if (e.TargetType != ModerationTargets.Post) return;
        var post = await posts.GetByIdAsync(e.TargetId, cancellationToken);
        if (post is null || post.Status != PostStatus.PendingReview) return;

        var result = e.Approved ? post.Approve(clock.UtcNow) : post.RejectByModerator(e.Note ?? "Vi phạm quy định nội dung");
        if (result.IsSuccess) await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// FR-MATCH-04: lớp đến từ bài đăng bị huỷ khi CHƯA học chính thức (vd. gia sư từ chối sau buổi học thử)
/// → mở lại bài đăng để học viên chọn gia sư khác.
/// </summary>
internal sealed class ClassCancelledHandler(
    IStudentPostRepository posts, IDateTimeProvider clock, IMatchingUnitOfWork unitOfWork, ILogger<ClassCancelledHandler> logger)
    : IIntegrationEventHandler<ClassCancelledIntegrationEvent>
{
    public async Task Handle(ClassCancelledIntegrationEvent e, CancellationToken cancellationToken)
    {
        if (e.WasActive || e.SourceType != MatchSources.Post) return;

        var post = await posts.GetByIdAsync(e.SourceId, cancellationToken);
        if (post is null || post.Reopen(clock.UtcNow).IsFailure) return;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Mở lại bài đăng #{PostId} vì lớp #{ClassId} bị huỷ trước khi học chính thức", post.Id, e.ClassId);
    }
}
