using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Moderation.Contracts;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.Modules.Reviews.Contracts;
using TutorMatch.Modules.Reviews.Domain;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Reviews.Infrastructure.Features;

internal sealed record ReviewDto(
    long Id,
    long TutorUserId,
    string TutorName,
    long? StudentUserId,
    string StudentName,
    string? StudentAvatarUrl,
    long ClassId,
    int Expertise,
    int Method,
    int Attitude,
    int Punctuality,
    decimal Rating,
    string? Content,
    bool IsAnonymous,
    string Status,
    decimal? SentimentScore,
    string? FlagReason,
    string? TutorReply,
    DateTime? TutorRepliedAt,
    int OpenReports,
    DateTime CreatedAt);

internal sealed record ReviewSummaryDto(
    decimal Average, int Total, decimal Expertise, decimal Method, decimal Attitude, decimal Punctuality,
    IReadOnlyDictionary<int, int> Distribution);

internal sealed record TutorReviewsDto(ReviewSummaryDto Summary, IReadOnlyList<ReviewDto> Items);

internal sealed record EligibleClassDto(long ClassId, long TutorUserId, string TutorName, string? TutorAvatarUrl, string SubjectName, string ClassStatus);

/// <summary>Dựng DTO — ẩn danh tính học viên khi ẩn danh (trừ khi admin xem).</summary>
internal sealed class ReviewMapper(ReviewsDbContext db, IProfilesModuleApi profiles)
{
    public async Task<IReadOnlyList<ReviewDto>> MapAsync(IReadOnlyList<Review> reviews, bool revealAnonymous, CancellationToken ct)
    {
        var users = await profiles.GetUsersAsync(reviews.SelectMany(r => new[] { r.TutorUserId, r.StudentUserId }).Distinct().ToList(), ct);
        var ids = reviews.Select(r => r.Id).ToList();
        var reports = await db.Reports.AsNoTracking().Where(r => ids.Contains(r.ReviewId) && r.Status == ReportStatus.Open)
            .GroupBy(r => r.ReviewId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return reviews.Select(r =>
        {
            var hide = r.IsAnonymous && !revealAnonymous;
            var student = users.GetValueOrDefault(r.StudentUserId);
            return new ReviewDto(
                r.Id, r.TutorUserId, users.GetValueOrDefault(r.TutorUserId)?.FullName ?? $"#{r.TutorUserId}",
                hide ? null : r.StudentUserId,
                hide ? "Học viên ẩn danh" : student?.FullName ?? $"#{r.StudentUserId}",
                hide ? null : student?.AvatarUrl,
                r.ClassId, r.Expertise, r.Method, r.Attitude, r.Punctuality, r.Rating, r.Content, r.IsAnonymous, r.Status.ToString(),
                r.SentimentScore, r.FlagReason, r.TutorReply, r.TutorRepliedAt, reports.GetValueOrDefault(r.Id), r.CreatedAt);
        }).ToList();
    }

    public static ReviewSummaryDto Summarize(IReadOnlyList<Review> published)
    {
        static decimal Avg(IEnumerable<int> xs) => xs.Any() ? Math.Round((decimal)xs.Average(), 2) : 0;
        return new ReviewSummaryDto(
            published.Count == 0 ? 0 : Math.Round(published.Average(r => r.Rating), 2),
            published.Count,
            Avg(published.Select(r => r.Expertise)),
            Avg(published.Select(r => r.Method)),
            Avg(published.Select(r => r.Attitude)),
            Avg(published.Select(r => r.Punctuality)),
            Enumerable.Range(1, 5).ToDictionary(star => star, star => published.Count(r => (int)Math.Round(r.Rating, MidpointRounding.AwayFromZero) == star)));
    }
}

// ============================ Công khai: đánh giá của một gia sư ============================
internal sealed record GetTutorReviewsQuery(long TutorUserId, bool IncludeHidden) : IQuery<TutorReviewsDto>;

internal sealed class GetTutorReviewsHandler(ReviewsDbContext db, ReviewMapper mapper) : IQueryHandler<GetTutorReviewsQuery, TutorReviewsDto>
{
    public async Task<Result<TutorReviewsDto>> Handle(GetTutorReviewsQuery q, CancellationToken cancellationToken)
    {
        var all = await db.Reviews.AsNoTracking().Where(r => r.TutorUserId == q.TutorUserId)
            .OrderByDescending(r => r.CreatedAt).Take(200).ToListAsync(cancellationToken);
        var published = all.Where(r => r.Status == ReviewStatus.Published).ToList();
        var visible = q.IncludeHidden ? all : published;
        return new TutorReviewsDto(ReviewMapper.Summarize(published), await mapper.MapAsync(visible, false, cancellationToken));
    }
}

// ============================ Học viên ============================
internal sealed record GetMyWrittenReviewsQuery : IQuery<IReadOnlyList<ReviewDto>>;

internal sealed class GetMyWrittenReviewsHandler(ReviewsDbContext db, ICurrentUser currentUser, ReviewMapper mapper)
    : IQueryHandler<GetMyWrittenReviewsQuery, IReadOnlyList<ReviewDto>>
{
    public async Task<Result<IReadOnlyList<ReviewDto>>> Handle(GetMyWrittenReviewsQuery q, CancellationToken cancellationToken)
    {
        var me = currentUser.UserId!.Value;
        var reviews = await db.Reviews.AsNoTracking().Where(r => r.StudentUserId == me).OrderByDescending(r => r.CreatedAt).ToListAsync(cancellationToken);
        return Result.Success(await mapper.MapAsync(reviews, revealAnonymous: true, cancellationToken));
    }
}

/// <summary>Các lớp (ACTIVE / COMPLETED) học viên có thể đánh giá mà chưa đánh giá.</summary>
internal sealed record GetEligibleClassesQuery : IQuery<IReadOnlyList<EligibleClassDto>>;

internal sealed class GetEligibleClassesHandler(
    ReviewsDbContext db, ICurrentUser currentUser, ReviewEligibility eligibility, IProfilesModuleApi profiles, ICatalogModuleApi catalog)
    : IQueryHandler<GetEligibleClassesQuery, IReadOnlyList<EligibleClassDto>>
{
    public async Task<Result<IReadOnlyList<EligibleClassDto>>> Handle(GetEligibleClassesQuery q, CancellationToken cancellationToken)
    {
        var me = currentUser.UserId!.Value;
        var classes = await eligibility.ClassesOfStudentAsync(me, cancellationToken);
        var reviewed = await db.Reviews.AsNoTracking().Where(r => r.StudentUserId == me).Select(r => r.ClassId).ToListAsync(cancellationToken);
        var open = classes.Where(c => !reviewed.Contains(c.Id)).ToList();

        var tutors = await profiles.GetUsersAsync(open.Select(c => c.TutorUserId).Distinct().ToList(), cancellationToken);
        var subjects = (await catalog.GetSubjectsAsync(open.Select(c => c.SubjectId).Distinct().ToList(), cancellationToken)).ToDictionary(s => s.Id, s => s.Name);

        IReadOnlyList<EligibleClassDto> result = open.Select(c => new EligibleClassDto(
            c.Id, c.TutorUserId, tutors.GetValueOrDefault(c.TutorUserId)?.FullName ?? $"#{c.TutorUserId}",
            tutors.GetValueOrDefault(c.TutorUserId)?.AvatarUrl, subjects.GetValueOrDefault(c.SubjectId) ?? "", c.Status)).ToList();
        return Result.Success(result);
    }
}

/// <summary>Điều kiện đánh giá: học viên có lớp ACTIVE hoặc COMPLETED với gia sư (FR-RATE-01).</summary>
internal sealed class ReviewEligibility(IClassroomModuleApi classroom)
{
    private static readonly HashSet<string> AllowedStatuses = ["Active", "Completed"];

    public async Task<IReadOnlyList<ClassInfo>> ClassesOfStudentAsync(long studentId, CancellationToken ct) =>
        (await classroom.GetClassesOfStudentAsync(studentId, ct)).Where(c => AllowedStatuses.Contains(c.Status)).ToList();

    public async Task<ClassInfo?> FindAsync(long classId, long studentId, CancellationToken ct)
    {
        var cls = await classroom.GetClassAsync(classId, ct);
        return cls is not null && cls.StudentUserId == studentId && AllowedStatuses.Contains(cls.Status) ? cls : null;
    }
}

internal sealed record WriteReviewCommand(
    long ClassId, int Expertise, int Method, int Attitude, int Punctuality, string? Content, bool IsAnonymous) : ICommand<ReviewDto>;

internal sealed class WriteReviewValidator : AbstractValidator<WriteReviewCommand>
{
    public WriteReviewValidator()
    {
        RuleFor(c => c.Expertise).InclusiveBetween(1, 5).WithMessage("Chấm điểm chuyên môn từ 1 đến 5 sao.");
        RuleFor(c => c.Method).InclusiveBetween(1, 5).WithMessage("Chấm điểm phương pháp từ 1 đến 5 sao.");
        RuleFor(c => c.Attitude).InclusiveBetween(1, 5).WithMessage("Chấm điểm thái độ từ 1 đến 5 sao.");
        RuleFor(c => c.Punctuality).InclusiveBetween(1, 5).WithMessage("Chấm điểm đúng giờ từ 1 đến 5 sao.");
        RuleFor(c => c.Content).MaximumLength(1000).WithMessage("Nhận xét tối đa 1000 ký tự.");
    }
}

internal sealed class WriteReviewHandler(
    ReviewsDbContext db,
    ICurrentUser currentUser,
    ReviewEligibility eligibility,
    IModerationModuleApi moderation,
    RatingCalculator ratings,
    ReviewMapper mapper,
    IEventBus eventBus,
    IDateTimeProvider clock) : ICommandHandler<WriteReviewCommand, ReviewDto>
{
    public async Task<Result<ReviewDto>> Handle(WriteReviewCommand c, CancellationToken cancellationToken)
    {
        var me = currentUser.UserId!.Value;
        var cls = await eligibility.FindAsync(c.ClassId, me, cancellationToken);
        if (cls is null) return ReviewErrors.NotEligible;
        if (await db.Reviews.AnyAsync(r => r.StudentUserId == me && r.ClassId == c.ClassId, cancellationToken)) return ReviewErrors.AlreadyReviewed;

        var review = Review.Write(cls.TutorUserId, me, cls.Id, c.Expertise, c.Method, c.Attitude, c.Punctuality, c.Content, c.IsAnonymous, clock.UtcNow);

        // FR-MOD-01/02: lọc thông tin liên hệ / từ cấm + phân tích sắc thái (mâu thuẫn sao–nội dung, spam).
        var screening = moderation.Screen(review.Content);
        var sentiment = await moderation.AnalyzeReviewAsync(review.Content, (int)Math.Round(review.Rating), cancellationToken);
        review.ApplySentiment(sentiment.Score, sentiment.Engine);

        var reasons = screening.Reasons.ToList();
        if (sentiment.IsSuspicious && sentiment.Reason is not null) reasons.Add(sentiment.Reason);
        if (reasons.Count > 0) review.HoldForReview(string.Join("; ", reasons));

        db.Reviews.Add(review);
        await db.SaveChangesAsync(cancellationToken);

        if (review.Status == ReviewStatus.PendingReview)
        {
            await eventBus.PublishAsync(new ContentFlaggedIntegrationEvent(
                ModerationTargets.Review, review.Id, me, review.Content ?? "", reasons, screening.Matches), cancellationToken);
        }
        else
        {
            await ratings.RecalculateAsync(review.TutorUserId, cancellationToken);
            await eventBus.PublishAsync(new ReviewPublishedIntegrationEvent(review.Id, review.TutorUserId, review.Rating), cancellationToken);
        }

        return (await mapper.MapAsync([review], revealAnonymous: true, cancellationToken))[0];
    }
}

// ============================ Gia sư: đánh giá về tôi, phản hồi ============================
internal sealed record ReplyReviewCommand(long ReviewId, string Reply) : ICommand;

internal sealed class ReplyReviewValidator : AbstractValidator<ReplyReviewCommand>
{
    public ReplyReviewValidator() => RuleFor(c => c.Reply).NotEmpty().WithMessage("Nhập nội dung phản hồi.").MaximumLength(1000);
}

internal sealed class ReplyReviewHandler(ReviewsDbContext db, ICurrentUser currentUser, IDateTimeProvider clock) : ICommandHandler<ReplyReviewCommand>
{
    public async Task<Result> Handle(ReplyReviewCommand c, CancellationToken cancellationToken)
    {
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == c.ReviewId, cancellationToken);
        if (review is null) return ReviewErrors.NotFound;
        if (review.TutorUserId != currentUser.UserId) return ReviewErrors.NotYourReview;

        review.Reply(c.Reply, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ============================ Báo cáo đánh giá (FR-RATE-05) ============================
internal sealed record ReportReviewCommand(long ReviewId, string Reason) : ICommand;

internal sealed class ReportReviewValidator : AbstractValidator<ReportReviewCommand>
{
    public ReportReviewValidator() => RuleFor(c => c.Reason).NotEmpty().WithMessage("Nhập lý do báo cáo.").MaximumLength(500);
}

internal sealed class ReportReviewHandler(ReviewsDbContext db, ICurrentUser currentUser, IDateTimeProvider clock) : ICommandHandler<ReportReviewCommand>
{
    public async Task<Result> Handle(ReportReviewCommand c, CancellationToken cancellationToken)
    {
        var me = currentUser.UserId!.Value;
        if (!await db.Reviews.AnyAsync(r => r.Id == c.ReviewId && r.Status != ReviewStatus.Hidden, cancellationToken)) return ReviewErrors.NotFound;
        if (await db.Reports.AnyAsync(r => r.ReviewId == c.ReviewId && r.ReporterUserId == me, cancellationToken)) return ReviewErrors.AlreadyReported;

        db.Reports.Add(ReviewReport.File(c.ReviewId, me, c.Reason, clock.UtcNow));
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ============================ Admin ============================
internal sealed record AdminListReviewsQuery(string? Status, bool ReportedOnly) : IQuery<IReadOnlyList<ReviewDto>>;

internal sealed class AdminListReviewsHandler(ReviewsDbContext db, ReviewMapper mapper) : IQueryHandler<AdminListReviewsQuery, IReadOnlyList<ReviewDto>>
{
    public async Task<Result<IReadOnlyList<ReviewDto>>> Handle(AdminListReviewsQuery q, CancellationToken cancellationToken)
    {
        var query = db.Reviews.AsNoTracking();
        if (Enum.TryParse<ReviewStatus>(q.Status, true, out var status)) query = query.Where(r => r.Status == status);
        if (q.ReportedOnly)
        {
            var reported = db.Reports.Where(r => r.Status == ReportStatus.Open).Select(r => r.ReviewId);
            query = query.Where(r => reported.Contains(r.Id));
        }

        var reviews = await query.OrderByDescending(r => r.CreatedAt).Take(300).ToListAsync(cancellationToken);
        return Result.Success(await mapper.MapAsync(reviews, revealAnonymous: true, cancellationToken));
    }
}

internal sealed record ReportDto(long Id, long ReviewId, long ReporterUserId, string ReporterName, string Reason, string Status, string? ResolutionNote, DateTime CreatedAt);

internal sealed record AdminListReportsQuery(string? Status) : IQuery<IReadOnlyList<ReportDto>>;

internal sealed class AdminListReportsHandler(ReviewsDbContext db, IProfilesModuleApi profiles) : IQueryHandler<AdminListReportsQuery, IReadOnlyList<ReportDto>>
{
    public async Task<Result<IReadOnlyList<ReportDto>>> Handle(AdminListReportsQuery q, CancellationToken cancellationToken)
    {
        var query = db.Reports.AsNoTracking();
        if (Enum.TryParse<ReportStatus>(q.Status, true, out var status)) query = query.Where(r => r.Status == status);
        var reports = await query.OrderByDescending(r => r.CreatedAt).Take(300).ToListAsync(cancellationToken);
        var users = await profiles.GetUsersAsync(reports.Select(r => r.ReporterUserId).Distinct().ToList(), cancellationToken);

        IReadOnlyList<ReportDto> result = reports.Select(r => new ReportDto(r.Id, r.ReviewId, r.ReporterUserId,
            users.GetValueOrDefault(r.ReporterUserId)?.FullName ?? $"#{r.ReporterUserId}", r.Reason, r.Status.ToString(), r.ResolutionNote, r.CreatedAt)).ToList();
        return Result.Success(result);
    }
}

/// <summary>Admin ẩn / hiện đánh giá (FR-RATE-05). Ẩn → đóng các báo cáo đang mở là "đã xử lý".</summary>
internal sealed record SetReviewVisibilityCommand(long ReviewId, bool Visible, string? Reason) : ICommand;

internal sealed class SetReviewVisibilityHandler(ReviewsDbContext db, ICurrentUser currentUser, RatingCalculator ratings, IDateTimeProvider clock)
    : ICommandHandler<SetReviewVisibilityCommand>
{
    public async Task<Result> Handle(SetReviewVisibilityCommand c, CancellationToken cancellationToken)
    {
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == c.ReviewId, cancellationToken);
        if (review is null) return ReviewErrors.NotFound;

        if (c.Visible) review.Publish();
        else review.Hide(c.Reason);

        var openReports = await db.Reports.Where(r => r.ReviewId == review.Id && r.Status == ReportStatus.Open).ToListAsync(cancellationToken);
        foreach (var report in openReports) report.Resolve(upheld: !c.Visible, currentUser.UserId!.Value, c.Reason, clock.UtcNow);

        await db.SaveChangesAsync(cancellationToken);
        await ratings.RecalculateAsync(review.TutorUserId, cancellationToken);
        return Result.Success();
    }
}

internal sealed record DismissReportCommand(long ReportId, string? Note) : ICommand;

internal sealed class DismissReportHandler(ReviewsDbContext db, ICurrentUser currentUser, IDateTimeProvider clock) : ICommandHandler<DismissReportCommand>
{
    public async Task<Result> Handle(DismissReportCommand c, CancellationToken cancellationToken)
    {
        var report = await db.Reports.FirstOrDefaultAsync(r => r.Id == c.ReportId, cancellationToken);
        if (report is null) return ReviewErrors.ReportNotFound;
        report.Resolve(upheld: false, currentUser.UserId!.Value, c.Note, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ============================ Quyết định từ hàng đợi kiểm duyệt ============================
internal sealed class ReviewModerationDecidedHandler(ReviewsDbContext db, RatingCalculator ratings, IEventBus eventBus)
    : IIntegrationEventHandler<ModerationDecidedIntegrationEvent>
{
    public async Task Handle(ModerationDecidedIntegrationEvent e, CancellationToken cancellationToken)
    {
        if (e.TargetType != ModerationTargets.Review) return;
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == e.TargetId, cancellationToken);
        if (review is null || review.Status != ReviewStatus.PendingReview) return;

        if (e.Approved) review.Publish();
        else review.Hide(e.Note ?? "Vi phạm quy định nội dung");
        await db.SaveChangesAsync(cancellationToken);

        if (!e.Approved) return;
        await ratings.RecalculateAsync(review.TutorUserId, cancellationToken);
        await eventBus.PublishAsync(new ReviewPublishedIntegrationEvent(review.Id, review.TutorUserId, review.Rating), cancellationToken);
    }
}
