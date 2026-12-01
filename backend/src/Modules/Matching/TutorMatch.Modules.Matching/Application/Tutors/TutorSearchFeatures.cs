using FluentValidation;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Matching.Application.Ranking;
using TutorMatch.Modules.Matching.Domain;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.SharedKernel.Paging;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Matching.Application.Tutors;

/// <summary>
/// FR-MATCH-01 + FR-MATCH-02: lọc gia sư (Profiles áp Specification) rồi xếp hạng (Strategy) và phân trang.
/// </summary>
internal sealed record SearchTutorsQuery(
    long? SubjectId,
    decimal? MinFee,
    decimal? MaxFee,
    decimal? MinRating,
    int? MinExperience,
    string? TeachingMode,
    string? Gender,
    string? Keyword,
    decimal? Latitude,
    decimal? Longitude,
    decimal? MaxDistanceKm,
    decimal? Budget,
    string? Sort,
    int Page,
    int PageSize) : IQuery<PagedResult<TutorCardDto>>;

internal sealed class SearchTutorsValidator : AbstractValidator<SearchTutorsQuery>
{
    private static readonly string[] Sorts = ["best", "rating", "price_asc", "price_desc", "distance", "experience"];

    public SearchTutorsValidator()
    {
        RuleFor(q => q.Sort).Must(s => s is null || Sorts.Contains(s))
            .WithMessage($"sort: {string.Join(", ", Sorts)}.");
        RuleFor(q => q.MaxDistanceKm).GreaterThan(0).When(q => q.MaxDistanceKm is not null);
        RuleFor(q => q.MaxDistanceKm).Null().When(q => q.Latitude is null || q.Longitude is null)
            .WithMessage("Lọc theo khoảng cách cần toạ độ (latitude, longitude).");
    }
}

internal sealed class SearchTutorsHandler(IProfilesModuleApi profiles, TutorCardMapper mapper, TutorRanker ranker)
    : IQueryHandler<SearchTutorsQuery, PagedResult<TutorCardDto>>
{
    public async Task<Result<PagedResult<TutorCardDto>>> Handle(SearchTutorsQuery q, CancellationToken cancellationToken)
    {
        var candidates = await profiles.SearchTutorsAsync(new TutorSearchCriteria(
            q.SubjectId, q.MinFee, q.MaxFee, q.MinRating, q.MinExperience, q.TeachingMode, q.Gender, q.Keyword), cancellationToken);

        TeachingMode? mode = Enum.TryParse<TeachingMode>(q.TeachingMode, true, out var m) ? m : null;
        var ranked = ranker.Rank(candidates, new MatchContext(q.SubjectId, q.Budget ?? q.MaxFee, q.Latitude, q.Longitude, mode));

        if (q.MaxDistanceKm is { } maxKm)
            ranked = ranked.Where(r => r.Tutor.TeachingMode == nameof(TeachingMode.Online) || r.DistanceKm is null || r.DistanceKm <= maxKm).ToList();

        IEnumerable<RankedTutor> sorted = q.Sort switch
        {
            "rating" => ranked.OrderByDescending(r => r.Tutor.RatingAvg).ThenByDescending(r => r.Tutor.TotalReviews),
            "price_asc" => ranked.OrderBy(r => r.Tutor.TeachingFee),
            "price_desc" => ranked.OrderByDescending(r => r.Tutor.TeachingFee),
            "distance" => ranked.OrderBy(r => r.DistanceKm ?? decimal.MaxValue),
            "experience" => ranked.OrderByDescending(r => r.Tutor.ExperienceYears),
            _ => ranked, // "best": đã xếp theo điểm phù hợp
        };

        var page = new PageRequest(q.Page, q.PageSize);
        var pageItems = sorted.Skip(page.Skip).Take(page.PageSize).ToList();
        var cards = await mapper.MapAsync(pageItems, cancellationToken);
        return new PagedResult<TutorCardDto>(cards, page.Page, page.PageSize, ranked.Count);
    }
}

internal sealed record GetTutorQuery(long TutorUserId) : IQuery<TutorCardDto>;

internal sealed class GetTutorHandler(IProfilesModuleApi profiles, TutorCardMapper mapper, TutorRanker ranker)
    : IQueryHandler<GetTutorQuery, TutorCardDto>
{
    public async Task<Result<TutorCardDto>> Handle(GetTutorQuery q, CancellationToken cancellationToken)
    {
        var tutor = await profiles.GetTutorAsync(q.TutorUserId, cancellationToken);
        if (tutor is null) return MatchingErrors.TutorNotFound;

        var ranked = ranker.Rank([tutor], new MatchContext());
        return (await mapper.MapAsync(ranked, cancellationToken))[0];
    }
}

/// <summary>Gợi ý gia sư phù hợp nhất cho một bài đăng + lưu log điểm (ai_matching_logs).</summary>
internal sealed record GetRecommendedTutorsQuery(long PostId, int Top = 10) : IQuery<IReadOnlyList<TutorCardDto>>;

internal sealed class GetRecommendedTutorsHandler(
    ICurrentUser currentUser,
    IStudentPostRepository posts,
    IProfilesModuleApi profiles,
    TutorRanker ranker,
    TutorCardMapper mapper,
    IMatchingLogRepository logs,
    IDateTimeProvider clock,
    IMatchingUnitOfWork unitOfWork) : IQueryHandler<GetRecommendedTutorsQuery, IReadOnlyList<TutorCardDto>>
{
    public async Task<Result<IReadOnlyList<TutorCardDto>>> Handle(GetRecommendedTutorsQuery q, CancellationToken cancellationToken)
    {
        var post = await posts.GetByIdAsync(q.PostId, cancellationToken);
        if (post is null) return MatchingErrors.PostNotFound;
        if (!post.IsOwnedBy(currentUser.UserId!.Value) && !currentUser.IsInRole(Roles.Admin)) return MatchingErrors.NotPostOwner;

        var candidates = await profiles.SearchTutorsAsync(new TutorSearchCriteria(
            SubjectId: post.SubjectId,
            TeachingMode: post.TeachingMode == TeachingMode.Both ? null : post.TeachingMode.ToString()), cancellationToken);

        var top = ranker.Rank(candidates, new MatchContext(post.SubjectId, post.PreferredFee, post.Latitude, post.Longitude, post.TeachingMode))
            .Take(Math.Clamp(q.Top, 1, 20))
            .ToList();

        var now = clock.UtcNow;
        foreach (var r in top)
            logs.Add(MatchingLog.Record(post.Id, post.StudentUserId, r.Tutor.UserId, r.Score, r.Breakdown, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(await mapper.MapAsync(top, cancellationToken));
    }
}

/// <summary>Chuyển kết quả xếp hạng → DTO hiển thị (kèm tên môn học lấy qua contract Catalog).</summary>
internal sealed class TutorCardMapper(ICatalogModuleApi catalog)
{
    public async Task<IReadOnlyList<TutorCardDto>> MapAsync(IReadOnlyList<RankedTutor> ranked, CancellationToken cancellationToken)
    {
        var subjectIds = ranked.SelectMany(r => r.Tutor.SubjectIds).Distinct().ToList();
        var subjects = (await catalog.GetSubjectsAsync(subjectIds, cancellationToken)).ToDictionary(s => s.Id, s => s.Name);

        return ranked.Select(r =>
        {
            var t = r.Tutor;
            return new TutorCardDto(
                t.UserId, t.FullName, t.AvatarUrl, t.Gender, t.Bio, t.Address, t.ExperienceYears, t.TeachingFee,
                t.RatingAvg, t.TotalReviews, t.ResponseRate, t.TrustedBadge, t.IsKycVerified, t.TeachingMode,
                t.EducationLevel, t.University, t.Major,
                t.SubjectIds.Where(subjects.ContainsKey).Select(id => new SubjectRefDto(id, subjects[id])).ToList(),
                r.Score, r.DistanceKm, r.Breakdown);
        }).ToList();
    }
}
