using FluentValidation;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Modules.Matching.Contracts;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Matching.Domain;
using TutorMatch.Modules.Moderation.Contracts;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.SharedKernel.Paging;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Matching.Application.Posts;

// =====================================================================
// FR-POST-01 — Học viên tạo bài đăng tìm gia sư (có kiểm duyệt tự động FR-MOD-01)
// =====================================================================
internal sealed record CreatePostCommand(
    long SubjectId,
    string Title,
    string Description,
    decimal? PreferredFee,
    string? ScheduleNote,
    string? GradeLevel,
    string? Address,
    decimal? Latitude,
    decimal? Longitude,
    string TeachingMode,
    bool WantsTrial = true) : ICommand<PostDto>;

internal sealed class CreatePostValidator : AbstractValidator<CreatePostCommand>
{
    public CreatePostValidator()
    {
        RuleFor(c => c.SubjectId).GreaterThan(0).WithMessage("Chọn môn học.");
        RuleFor(c => c.Title).NotEmpty().WithMessage("Nhập tiêu đề bài đăng.").MaximumLength(StudentPost.TitleMaxLength);
        RuleFor(c => c.Description).NotEmpty().WithMessage("Mô tả yêu cầu học.").MaximumLength(4000);
        RuleFor(c => c.PreferredFee).InclusiveBetween(10_000, 10_000_000).When(c => c.PreferredFee is not null)
            .WithMessage("Học phí mong muốn từ 10.000đ đến 10.000.000đ / buổi.");
        RuleFor(c => c.TeachingMode).IsEnumName(typeof(TeachingMode), caseSensitive: false)
            .WithMessage("Hình thức: Online, Offline hoặc Both.");
        RuleFor(c => c.Address).NotEmpty().When(c => string.Equals(c.TeachingMode, "Offline", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Học tại nhà cần nhập địa chỉ.");
        RuleFor(c => c.ScheduleNote).MaximumLength(500);
        RuleFor(c => c.Latitude).InclusiveBetween(-90, 90).When(c => c.Latitude is not null);
        RuleFor(c => c.Longitude).InclusiveBetween(-180, 180).When(c => c.Longitude is not null);
    }
}

internal sealed class CreatePostHandler(
    ICurrentUser currentUser,
    ICatalogModuleApi catalog,
    IModerationModuleApi moderation,
    IStudentPostRepository posts,
    IDateTimeProvider clock,
    IMatchingUnitOfWork unitOfWork,
    IMatchingReadService reads,
    IEventBus eventBus) : ICommandHandler<CreatePostCommand, PostDto>
{
    public async Task<Result<PostDto>> Handle(CreatePostCommand c, CancellationToken cancellationToken)
    {
        var subject = (await catalog.GetSubjectsAsync([c.SubjectId], cancellationToken)).FirstOrDefault();
        if (subject is not { IsActive: true }) return MatchingErrors.SubjectInvalid;

        // Gọi module Moderation qua contract: quét SĐT/email/link trong tiêu đề + mô tả (BR-01).
        var screening = moderation.Screen($"{c.Title}\n{c.Description}\n{c.ScheduleNote}");

        var post = StudentPost.Create(
            currentUser.UserId!.Value, c.SubjectId, c.Title, c.Description, c.PreferredFee, c.ScheduleNote, c.GradeLevel,
            c.Address, c.Latitude, c.Longitude, Enum.Parse<TeachingMode>(c.TeachingMode, true), c.WantsTrial,
            screening.Reasons, clock.UtcNow);

        posts.Add(post);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // FR-MOD-03: nội dung rủi ro → đưa vào hàng đợi duyệt tay của module Moderation.
        if (screening.IsFlagged)
            await eventBus.PublishAsync(new ContentFlaggedIntegrationEvent(
                ModerationTargets.Post, post.Id, post.StudentUserId, $"{post.Title}\n{post.Description}", screening.Reasons, screening.Matches),
                cancellationToken);

        return (await reads.GetPostDetailAsync(post.Id, currentUser.UserId, false, cancellationToken))!.Post;
    }
}

// ---------- Danh sách / chi tiết ----------
internal sealed record GetMyPostsQuery : IQuery<IReadOnlyList<PostDto>>;

internal sealed class GetMyPostsHandler(ICurrentUser currentUser, IMatchingReadService reads)
    : IQueryHandler<GetMyPostsQuery, IReadOnlyList<PostDto>>
{
    public async Task<Result<IReadOnlyList<PostDto>>> Handle(GetMyPostsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await reads.GetStudentPostsAsync(currentUser.UserId!.Value, cancellationToken));
}

internal sealed record GetPostDetailQuery(long PostId) : IQuery<PostDetailDto>;

internal sealed class GetPostDetailHandler(ICurrentUser currentUser, IMatchingReadService reads)
    : IQueryHandler<GetPostDetailQuery, PostDetailDto>
{
    public async Task<Result<PostDetailDto>> Handle(GetPostDetailQuery query, CancellationToken cancellationToken)
    {
        var detail = await reads.GetPostDetailAsync(query.PostId, currentUser.UserId, currentUser.IsInRole(Roles.Admin), cancellationToken);
        return detail is null ? MatchingErrors.PostNotFound : detail;
    }
}

/// <summary>FR-POST-02: gia sư lọc và tìm bài đăng đang mở.</summary>
internal sealed record BrowseOpenPostsQuery(long? SubjectId, string? TeachingMode, decimal? MinFee, string? Search, int Page, int PageSize)
    : IQuery<PagedResult<PostDto>>;

internal sealed class BrowseOpenPostsHandler(ICurrentUser currentUser, IMatchingReadService reads)
    : IQueryHandler<BrowseOpenPostsQuery, PagedResult<PostDto>>
{
    public async Task<Result<PagedResult<PostDto>>> Handle(BrowseOpenPostsQuery q, CancellationToken cancellationToken) =>
        Result.Success(await reads.BrowseOpenPostsAsync(
            new PostBrowseFilter(q.SubjectId, q.TeachingMode, q.MinFee, q.Search), currentUser.UserId!.Value,
            new PageRequest(q.Page, q.PageSize), cancellationToken));
}

// =====================================================================
// FR-POST-03 — Gia sư gửi yêu cầu nhận lớp (bắt buộc đã KYC — FR-KYC-04)
// =====================================================================
internal sealed record ApplyToPostCommand(long PostId, string? Message, decimal? ProposedFee) : ICommand<PostDetailDto>;

internal sealed class ApplyToPostValidator : AbstractValidator<ApplyToPostCommand>
{
    public ApplyToPostValidator()
    {
        RuleFor(c => c.Message).MaximumLength(1000);
        RuleFor(c => c.ProposedFee).InclusiveBetween(10_000, 10_000_000).When(c => c.ProposedFee is not null)
            .WithMessage("Học phí đề xuất từ 10.000đ đến 10.000.000đ / buổi.");
    }
}

internal sealed class ApplyToPostHandler(
    ICurrentUser currentUser,
    IProfilesModuleApi profiles,
    IModerationModuleApi moderation,
    IStudentPostRepository posts,
    IDateTimeProvider clock,
    IMatchingUnitOfWork unitOfWork,
    IMatchingReadService reads,
    IEventBus eventBus) : ICommandHandler<ApplyToPostCommand, PostDetailDto>
{
    public async Task<Result<PostDetailDto>> Handle(ApplyToPostCommand c, CancellationToken cancellationToken)
    {
        var tutorId = currentUser.UserId!.Value;
        if (!await profiles.IsTutorKycVerifiedAsync(tutorId, cancellationToken)) return MatchingErrors.KycRequired;

        var post = await posts.GetByIdAsync(c.PostId, cancellationToken);
        if (post is null) return MatchingErrors.PostNotFound;

        // Lời nhắn cũng không được chứa SĐT/email (BR-01) — ẩn đi thay vì chặn.
        var message = moderation.Screen(c.Message).IsFlagged ? "[Nội dung liên hệ đã bị ẩn theo quy định]" : c.Message;

        var applied = post.Apply(tutorId, message, c.ProposedFee, clock.UtcNow);
        if (applied.IsFailure) return applied.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await eventBus.PublishAsync(new ApplicationSubmittedIntegrationEvent(post.Id, post.Title, post.StudentUserId, tutorId), cancellationToken);
        return (await reads.GetPostDetailAsync(post.Id, tutorId, false, cancellationToken))!;
    }
}

internal sealed record WithdrawApplicationCommand(long PostId) : ICommand;

internal sealed class WithdrawApplicationHandler(
    ICurrentUser currentUser, IStudentPostRepository posts, IDateTimeProvider clock, IMatchingUnitOfWork unitOfWork)
    : ICommandHandler<WithdrawApplicationCommand>
{
    public async Task<Result> Handle(WithdrawApplicationCommand c, CancellationToken cancellationToken)
    {
        var post = await posts.GetByIdAsync(c.PostId, cancellationToken);
        if (post is null) return MatchingErrors.PostNotFound;

        var result = post.Withdraw(currentUser.UserId!.Value, clock.UtcNow);
        if (result.IsSuccess) await unitOfWork.SaveChangesAsync(cancellationToken);
        return result;
    }
}

internal sealed record GetMyApplicationsQuery : IQuery<IReadOnlyList<MyApplicationDto>>;

internal sealed class GetMyApplicationsHandler(ICurrentUser currentUser, IMatchingReadService reads)
    : IQueryHandler<GetMyApplicationsQuery, IReadOnlyList<MyApplicationDto>>
{
    public async Task<Result<IReadOnlyList<MyApplicationDto>>> Handle(GetMyApplicationsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await reads.GetTutorApplicationsAsync(currentUser.UserId!.Value, cancellationToken));
}

// =====================================================================
// BR-02 — Học viên chấp nhận / từ chối gia sư ứng tuyển, đóng bài
// =====================================================================
internal sealed record AcceptApplicationCommand(long PostId, long ApplicationId) : ICommand<PostDetailDto>;

internal sealed class AcceptApplicationHandler(
    ICurrentUser currentUser, IStudentPostRepository posts, IDateTimeProvider clock, IMatchingUnitOfWork unitOfWork, IMatchingReadService reads)
    : ICommandHandler<AcceptApplicationCommand, PostDetailDto>
{
    public async Task<Result<PostDetailDto>> Handle(AcceptApplicationCommand c, CancellationToken cancellationToken)
    {
        var post = await posts.GetByIdAsync(c.PostId, cancellationToken);
        if (post is null) return MatchingErrors.PostNotFound;

        var accepted = post.Accept(c.ApplicationId, currentUser.UserId!.Value, clock.UtcNow);
        if (accepted.IsFailure) return accepted.Error;

        // SaveChanges → phát PostMatchedDomainEvent → MatchConfirmed → module Classroom tạo lớp.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reads.GetPostDetailAsync(post.Id, currentUser.UserId, false, cancellationToken))!;
    }
}

internal sealed record RejectApplicationCommand(long PostId, long ApplicationId) : ICommand;

internal sealed class RejectApplicationHandler(
    ICurrentUser currentUser, IStudentPostRepository posts, IDateTimeProvider clock, IMatchingUnitOfWork unitOfWork)
    : ICommandHandler<RejectApplicationCommand>
{
    public async Task<Result> Handle(RejectApplicationCommand c, CancellationToken cancellationToken)
    {
        var post = await posts.GetByIdAsync(c.PostId, cancellationToken);
        if (post is null) return MatchingErrors.PostNotFound;

        var result = post.RejectApplication(c.ApplicationId, currentUser.UserId!.Value, clock.UtcNow);
        if (result.IsSuccess) await unitOfWork.SaveChangesAsync(cancellationToken);
        return result;
    }
}

internal sealed record ClosePostCommand(long PostId) : ICommand;

internal sealed class ClosePostHandler(
    ICurrentUser currentUser, IStudentPostRepository posts, IDateTimeProvider clock, IMatchingUnitOfWork unitOfWork)
    : ICommandHandler<ClosePostCommand>
{
    public async Task<Result> Handle(ClosePostCommand c, CancellationToken cancellationToken)
    {
        var post = await posts.GetByIdAsync(c.PostId, cancellationToken);
        if (post is null) return MatchingErrors.PostNotFound;

        var result = post.Close(currentUser.UserId!.Value, clock.UtcNow);
        if (result.IsSuccess) await unitOfWork.SaveChangesAsync(cancellationToken);
        return result;
    }
}

// =====================================================================
// Admin — duyệt bài bị bộ lọc giữ lại (FR-MOD-04)
// =====================================================================
internal sealed record GetPostsForAdminQuery(string? Status, string? Search, int Page, int PageSize) : IQuery<PagedResult<PostDto>>;

internal sealed class GetPostsForAdminHandler(IMatchingReadService reads) : IQueryHandler<GetPostsForAdminQuery, PagedResult<PostDto>>
{
    public async Task<Result<PagedResult<PostDto>>> Handle(GetPostsForAdminQuery q, CancellationToken cancellationToken) =>
        Result.Success(await reads.GetPostsForAdminAsync(q.Status, q.Search, new PageRequest(q.Page, q.PageSize), cancellationToken));
}

internal sealed record ModeratePostCommand(long PostId, bool Approve, string? Reason) : ICommand;

internal sealed class ModeratePostValidator : AbstractValidator<ModeratePostCommand>
{
    public ModeratePostValidator() =>
        RuleFor(c => c.Reason).NotEmpty().When(c => !c.Approve).WithMessage("Nhập lý do từ chối.");
}

internal sealed class ModeratePostHandler(
    IStudentPostRepository posts, IDateTimeProvider clock, IMatchingUnitOfWork unitOfWork, IEventBus eventBus)
    : ICommandHandler<ModeratePostCommand>
{
    public async Task<Result> Handle(ModeratePostCommand c, CancellationToken cancellationToken)
    {
        var post = await posts.GetByIdAsync(c.PostId, cancellationToken);
        if (post is null) return MatchingErrors.PostNotFound;

        var result = c.Approve ? post.Approve(clock.UtcNow) : post.RejectByModerator(c.Reason!);
        if (result.IsFailure) return result;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        // Đồng bộ hàng đợi kiểm duyệt (khi admin duyệt ngay ở màn Bài đăng).
        await eventBus.PublishAsync(new PostModeratedIntegrationEvent(post.Id, c.Approve), cancellationToken);
        return Result.Success();
    }
}
