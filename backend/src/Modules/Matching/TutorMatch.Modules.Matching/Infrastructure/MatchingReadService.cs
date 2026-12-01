using Microsoft.EntityFrameworkCore;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Matching.Application;
using TutorMatch.Modules.Matching.Domain;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.SharedKernel.Paging;

namespace TutorMatch.Modules.Matching.Infrastructure;

/// <summary>
/// Phía đọc (CQRS). Dữ liệu của Matching lấy bằng EF; tên người dùng và môn học lấy theo lô
/// qua contract của Profiles và Catalog (không JOIN chéo schema).
/// </summary>
internal sealed class MatchingReadService(MatchingDbContext db, IProfilesModuleApi profiles, ICatalogModuleApi catalog)
    : IMatchingReadService
{
    public async Task<IReadOnlyList<PostDto>> GetStudentPostsAsync(long studentUserId, CancellationToken cancellationToken)
    {
        var posts = await db.Posts.AsNoTracking()
            .Where(p => p.StudentUserId == studentUserId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);
        return await ToDtosAsync(posts, viewerTutorId: null, cancellationToken);
    }

    public async Task<PostDetailDto?> GetPostDetailAsync(long postId, long? viewerUserId, bool viewerIsAdmin, CancellationToken cancellationToken)
    {
        var post = await db.Posts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == postId, cancellationToken);
        if (post is null) return null;

        var isOwner = viewerUserId == post.StudentUserId;
        // Bài chưa duyệt chỉ chủ bài và admin xem được.
        if (post.Status == PostStatus.PendingReview && !isOwner && !viewerIsAdmin) return null;

        var dto = (await ToDtosAsync([post], viewerUserId, cancellationToken))[0];
        if (!isOwner && !viewerIsAdmin) return new PostDetailDto(dto, []);

        var tutors = await profiles.GetTutorsAsync(post.Applications.Select(a => a.TutorUserId).ToList(), cancellationToken);
        var applicants = post.Applications
            .OrderBy(a => a.Status == ApplicationStatus.Pending ? 0 : 1)
            .ThenByDescending(a => a.AppliedAt)
            .Select(a =>
            {
                var t = tutors.GetValueOrDefault(a.TutorUserId);
                return new ApplicantDto(
                    a.Id, a.TutorUserId, t?.FullName ?? $"Gia sư #{a.TutorUserId}", t?.AvatarUrl, t?.RatingAvg ?? 0,
                    t?.TotalReviews ?? 0, t?.TrustedBadge ?? false, t?.ExperienceYears ?? 0, t?.TeachingFee ?? 0,
                    a.Message, a.ProposedFee, a.Status.ToString(), a.AppliedAt);
            })
            .ToList();

        return new PostDetailDto(dto, applicants);
    }

    public async Task<PagedResult<PostDto>> BrowseOpenPostsAsync(
        PostBrowseFilter filter, long tutorUserId, PageRequest page, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var query = db.Posts.AsNoTracking().Where(p => p.Status == PostStatus.Open && p.ExpiresAt > now);

        if (filter.SubjectId is { } subjectId) query = query.Where(p => p.SubjectId == subjectId);
        if (Enum.TryParse<TeachingMode>(filter.TeachingMode, true, out var mode) && mode != TeachingMode.Both)
            query = query.Where(p => p.TeachingMode == mode || p.TeachingMode == TeachingMode.Both);
        if (filter.MinFee is { } minFee) query = query.Where(p => p.PreferredFee == null || p.PreferredFee >= minFee);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(p => p.Title.Contains(term) || p.Description.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var posts = await query.OrderByDescending(p => p.CreatedAt).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<PostDto>(await ToDtosAsync(posts, tutorUserId, cancellationToken), page.Page, page.PageSize, total);
    }

    public async Task<IReadOnlyList<MyApplicationDto>> GetTutorApplicationsAsync(long tutorUserId, CancellationToken cancellationToken)
    {
        var posts = await db.Posts.AsNoTracking()
            .Where(p => p.Applications.Any(a => a.TutorUserId == tutorUserId))
            .ToListAsync(cancellationToken);
        var dtos = (await ToDtosAsync(posts, tutorUserId, cancellationToken)).ToDictionary(d => d.Id);

        return posts
            .SelectMany(p => p.Applications.Where(a => a.TutorUserId == tutorUserId).Select(a => (Post: p, App: a)))
            .OrderByDescending(x => x.App.AppliedAt)
            .Select(x => new MyApplicationDto(x.App.Id, x.App.Status.ToString(), x.App.ProposedFee, x.App.Message, x.App.AppliedAt, dtos[x.Post.Id]))
            .ToList();
    }

    public async Task<IReadOnlyList<ClassRequestDto>> GetClassRequestsAsync(long userId, bool asTutor, CancellationToken cancellationToken)
    {
        var requests = await db.ClassRequests.AsNoTracking()
            .Where(r => asTutor ? r.TutorUserId == userId : r.StudentUserId == userId)
            .OrderBy(r => r.Status == ClassRequestStatus.Pending ? 0 : 1)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
        return await ToRequestDtosAsync(requests, cancellationToken);
    }

    public async Task<ClassRequestDto?> GetClassRequestAsync(long requestId, CancellationToken cancellationToken)
    {
        var request = await db.ClassRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);
        return request is null ? null : (await ToRequestDtosAsync([request], cancellationToken))[0];
    }

    public async Task<PagedResult<PostDto>> GetPostsForAdminAsync(string? status, string? search, PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Posts.AsNoTracking();
        if (Enum.TryParse<PostStatus>(status, true, out var s)) query = query.Where(p => p.Status == s);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.Title.Contains(term) || p.Description.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var posts = await query
            .OrderBy(p => p.Status == PostStatus.PendingReview ? 0 : 1)
            .ThenByDescending(p => p.CreatedAt)
            .Skip(page.Skip).Take(page.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<PostDto>(await ToDtosAsync(posts, null, cancellationToken), page.Page, page.PageSize, total);
    }

    // ------------------------------------------------------------------
    private async Task<IReadOnlyList<PostDto>> ToDtosAsync(IReadOnlyList<StudentPost> posts, long? viewerTutorId, CancellationToken cancellationToken)
    {
        var userIds = posts.Select(p => p.StudentUserId)
            .Concat(posts.Where(p => p.MatchedTutorUserId != null).Select(p => p.MatchedTutorUserId!.Value))
            .ToList();
        var users = await profiles.GetUsersAsync(userIds, cancellationToken);
        var subjects = await SubjectNamesAsync(posts.Select(p => p.SubjectId), cancellationToken);

        return posts.Select(p => new PostDto(
                p.Id, p.Title, p.Description, p.SubjectId, subjects.GetValueOrDefault(p.SubjectId, "Môn học"), p.PreferredFee,
                p.ScheduleNote, p.GradeLevel, p.Address, p.TeachingMode.ToString(), p.WantsTrial, p.Status.ToString(),
                p.ModerationNote, p.ExpiresAt, p.CreatedAt,
                p.Applications.Count(a => a.Status is ApplicationStatus.Pending or ApplicationStatus.Accepted),
                Person(users, p.StudentUserId),
                p.MatchedTutorUserId is { } tutorId ? Person(users, tutorId) : null,
                viewerTutorId is { } viewer
                    ? p.Applications.Where(a => a.TutorUserId == viewer).OrderByDescending(a => a.AppliedAt).FirstOrDefault()?.Status.ToString()
                    : null))
            .ToList();
    }

    private async Task<IReadOnlyList<ClassRequestDto>> ToRequestDtosAsync(IReadOnlyList<ClassRequest> requests, CancellationToken cancellationToken)
    {
        var users = await profiles.GetUsersAsync(requests.SelectMany(r => new[] { r.StudentUserId, r.TutorUserId }).ToList(), cancellationToken);
        var subjects = await SubjectNamesAsync(requests.Select(r => r.SubjectId), cancellationToken);

        return requests.Select(r => new ClassRequestDto(
                r.Id, Person(users, r.StudentUserId), Person(users, r.TutorUserId), r.SubjectId,
                subjects.GetValueOrDefault(r.SubjectId, "Môn học"), r.Message, r.ProposedSchedule, r.TeachingMode.ToString(),
                r.Address, r.ProposedFee, r.IsTrial, r.Status.ToString(), r.RejectReason, r.CreatedAt, r.RespondedAt))
            .ToList();
    }

    private async Task<Dictionary<long, string>> SubjectNamesAsync(IEnumerable<long> ids, CancellationToken cancellationToken) =>
        (await catalog.GetSubjectsAsync(ids.Distinct().ToList(), cancellationToken)).ToDictionary(s => s.Id, s => s.Name);

    private static PersonDto Person(IReadOnlyDictionary<long, UserSummary> users, long id) =>
        users.TryGetValue(id, out var u) ? new PersonDto(u.Id, u.FullName, u.AvatarUrl) : new PersonDto(id, $"Người dùng #{id}", null);
}

/// <summary>Contract công khai: số liệu tổng hợp cho Analytics (không lộ entity ra ngoài).</summary>
internal sealed class MatchingModuleApi(MatchingDbContext db) : TutorMatch.Modules.Matching.Contracts.IMatchingModuleApi
{
    public async Task<TutorMatch.Modules.Matching.Contracts.MatchingStats> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var posts = await db.Posts.AsNoTracking().IgnoreAutoIncludes()
            .Select(p => new { p.Status, p.SubjectId, p.CreatedAt, p.PreferredFee })
            .ToListAsync(cancellationToken);
        var requests = await db.ClassRequests.AsNoTracking().Select(r => r.Status).ToListAsync(cancellationToken);

        static decimal Median(List<decimal> xs)
        {
            xs.Sort();
            return xs.Count == 0 ? 0 : xs.Count % 2 == 1 ? xs[xs.Count / 2] : (xs[xs.Count / 2 - 1] + xs[xs.Count / 2]) / 2;
        }

        return new TutorMatch.Modules.Matching.Contracts.MatchingStats(
            posts.Count,
            posts.Count(p => p.Status == PostStatus.Open),
            posts.Count(p => p.Status == PostStatus.Matched),
            posts.Count(p => p.Status == PostStatus.PendingReview),
            requests.Count,
            requests.Count(r => r == ClassRequestStatus.Accepted),
            posts.Where(p => p.Status == PostStatus.Open).GroupBy(p => p.SubjectId).ToDictionary(g => g.Key, g => g.Count()),
            posts.GroupBy(p => p.SubjectId).ToDictionary(g => g.Key, g => g.Count()),
            // Giờ VN = UTC+7: giờ đăng bài phản ánh khung giờ phụ huynh/học viên hoạt động nhiều.
            posts.GroupBy(p => (p.CreatedAt.Hour + 7) % 24).ToDictionary(g => g.Key, g => g.Count()),
            posts.Where(p => p.PreferredFee != null).GroupBy(p => p.SubjectId)
                .ToDictionary(g => g.Key, g => Median(g.Select(p => p.PreferredFee!.Value).ToList())));
    }
}
