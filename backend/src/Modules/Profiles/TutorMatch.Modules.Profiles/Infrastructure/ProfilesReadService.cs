using Microsoft.EntityFrameworkCore;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Identity.Contracts;
using TutorMatch.Modules.Profiles.Application;
using TutorMatch.Modules.Profiles.Application.Kyc;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.Modules.Profiles.Domain;
using TutorMatch.SharedKernel.Paging;

namespace TutorMatch.Modules.Profiles.Infrastructure;

/// <summary>Phía đọc (CQRS). Tên môn học lấy qua contract Catalog thay vì JOIN sang schema catalog.</summary>
internal sealed class ProfilesReadService(ProfilesDbContext db, ICatalogModuleApi catalog) : IProfilesReadService
{
    public async Task<MyProfileDto?> GetProfileAsync(long userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) return null;

        TutorProfileDto? tutorDto = null;
        StudentProfileDto? studentDto = null;

        if (await db.TutorProfiles.AsNoTracking().FirstOrDefaultAsync(t => t.UserId == userId, cancellationToken) is { } tutor)
        {
            var documents = await db.KycDocuments.AsNoTracking()
                .Where(d => d.UserId == userId)
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync(cancellationToken);

            tutorDto = new TutorProfileDto(
                tutor.ExperienceYears, tutor.TeachingFee, tutor.EducationLevel, tutor.University, tutor.Major,
                tutor.TeachingMode.ToString(), tutor.RatingAvg, tutor.TotalReviews, tutor.TrustedBadge, tutor.IsKycVerified,
                tutor.KycStatus.ToString(), tutor.KycRejectReason,
                await ResolveSubjectsAsync(tutor.Subjects.Select(s => s.SubjectId), cancellationToken),
                documents.Select(KycMapping.ToDto).ToList());
        }

        if (await db.StudentProfiles.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken) is { } student)
        {
            studentDto = new StudentProfileDto(
                student.Grade, student.ParentName, student.ParentPhone, student.LearningGoal, student.BudgetMin, student.BudgetMax,
                await ResolveSubjectsAsync(student.Subjects.Select(s => s.SubjectId), cancellationToken));
        }

        return new MyProfileDto(
            user.Id, user.Email, user.Phone, user.Role, user.AccountStatus, user.FullName, user.Gender?.ToString(),
            user.BirthDate, user.AvatarUrl, user.Address, user.Latitude, user.Longitude, user.Bio, user.CreatedAt,
            tutorDto, studentDto);
    }

    public async Task<PagedResult<AdminUserListItemDto>> GetUsersAsync(UserFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        var users = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Role))
            users = users.Where(u => u.Role == filter.Role.ToUpper());
        if (!string.IsNullOrWhiteSpace(filter.Status))
            users = users.Where(u => u.AccountStatus == filter.Status);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            users = users.Where(u => u.FullName.Contains(term) || u.Email.Contains(term) || u.Phone.Contains(term));
        }

        var total = await users.CountAsync(cancellationToken);

        var items = await (
                from u in users
                join t in db.TutorProfiles on u.Id equals t.UserId into tj
                from t in tj.DefaultIfEmpty()
                join s in db.StudentProfiles on u.Id equals s.UserId into sj
                from s in sj.DefaultIfEmpty()
                orderby u.CreatedAt descending
                select new
                {
                    u.Id, u.FullName, u.Email, u.Phone, u.Role, u.AccountStatus, u.AvatarUrl, u.Gender, u.Address, u.CreatedAt,
                    Grade = s == null ? null : s.Grade,
                    ParentName = s == null ? null : s.ParentName,
                    IsKycVerified = t == null ? (bool?)null : t.IsKycVerified,
                })
            .Skip(page.Skip).Take(page.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<AdminUserListItemDto>(
            items.Select(x => new AdminUserListItemDto(
                x.Id, x.FullName, x.Email, x.Phone, x.Role, x.AccountStatus, x.AvatarUrl, x.Gender?.ToString(), x.Address,
                x.CreatedAt, x.Grade, x.ParentName, x.IsKycVerified)).ToList(),
            page.Page, page.PageSize, total);
    }

    public async Task<IReadOnlyList<KycRequestDto>> GetKycRequestsAsync(KycStatus? status, CancellationToken cancellationToken)
    {
        var rows = await (
                from t in db.TutorProfiles.AsNoTracking()
                join u in db.Users.AsNoTracking() on t.UserId equals u.Id
                where t.KycStatus != KycStatus.None && (status == null || t.KycStatus == status)
                orderby t.KycSubmittedAt descending
                select new { Tutor = t, User = u })
            .ToListAsync(cancellationToken);

        var userIds = rows.Select(r => r.Tutor.UserId).ToList();
        var documents = (await db.KycDocuments.AsNoTracking()
                .Where(d => userIds.Contains(d.UserId))
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync(cancellationToken))
            .ToLookup(d => d.UserId);

        return rows.Select(r => new KycRequestDto(
                r.Tutor.UserId, r.User.FullName, r.User.AvatarUrl, r.User.Email, r.User.Phone,
                r.Tutor.University, r.Tutor.Major, r.Tutor.KycStatus.ToString(), r.Tutor.KycSubmittedAt, r.Tutor.KycRejectReason,
                documents[r.Tutor.UserId].Select(KycMapping.ToDto).ToList()))
            .ToList();
    }

    private async Task<IReadOnlyList<SubjectRefDto>> ResolveSubjectsAsync(IEnumerable<long> subjectIds, CancellationToken cancellationToken)
    {
        var ids = subjectIds.ToList();
        if (ids.Count == 0) return [];

        var subjects = await catalog.GetSubjectsAsync(ids, cancellationToken);
        return subjects.OrderBy(s => s.Name).Select(s => new SubjectRefDto(s.Id, s.Name)).ToList();
    }
}

/// <summary>Hiện thực contract công khai cho module khác.</summary>
internal sealed class ProfilesModuleApi(ProfilesDbContext db) : IProfilesModuleApi
{
    public async Task<UserSummary?> GetUserAsync(long userId, CancellationToken cancellationToken = default) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserSummary(u.Id, u.FullName, u.AvatarUrl, u.Role))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<long, int>> CountTutorsBySubjectAsync(
        IReadOnlyCollection<long> subjectIds, CancellationToken cancellationToken = default)
    {
        if (subjectIds.Count == 0) return new Dictionary<long, int>();

        return await db.TutorProfiles.AsNoTracking()
            .SelectMany(t => t.Subjects)
            .Where(s => subjectIds.Contains(s.SubjectId))
            .GroupBy(s => s.SubjectId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
    }

    public Task<bool> IsTutorKycVerifiedAsync(long userId, CancellationToken cancellationToken = default) =>
        db.TutorProfiles.AsNoTracking().AnyAsync(t => t.UserId == userId && t.IsKycVerified, cancellationToken);

    public async Task<IReadOnlyDictionary<long, UserSummary>> GetUsersAsync(
        IReadOnlyCollection<long> userIds, CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0) return new Dictionary<long, UserSummary>();

        var ids = userIds.Distinct().ToList();
        // IgnoreQueryFilters: lớp học cũ vẫn hiển thị được tên người dùng đã bị xoá mềm.
        return await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new UserSummary(u.Id, u.FullName, u.AvatarUrl, u.Role))
            .ToDictionaryAsync(u => u.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<TutorCandidate>> SearchTutorsAsync(
        TutorSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        TeachingMode? mode = Enum.TryParse<TeachingMode>(criteria.TeachingMode, true, out var parsed) ? parsed : null;
        var spec = TutorSpecs.Build(criteria.SubjectId, criteria.MinFee, criteria.MaxFee, criteria.MinRating,
            criteria.MinExperienceYears, mode, criteria.OnlyKycVerified);

        var users = db.Users.AsNoTracking().Where(u => u.AccountStatus == AccountStatuses.Active);
        if (Enum.TryParse<Gender>(criteria.Gender, true, out var gender))
            users = users.Where(u => u.Gender == gender);
        if (!string.IsNullOrWhiteSpace(criteria.Keyword))
        {
            var keyword = criteria.Keyword.Trim();
            users = users.Where(u => u.FullName.Contains(keyword) || (u.Bio != null && u.Bio.Contains(keyword)));
        }

        var rows = await (
                from t in db.TutorProfiles.AsNoTracking().Where(spec.ToExpression())
                join u in users on t.UserId equals u.Id
                orderby t.RatingAvg descending
                select new { Tutor = t, User = u })
            .Take(Math.Clamp(criteria.Limit, 1, 500))
            .ToListAsync(cancellationToken);

        return rows.Select(r => ToCandidate(r.Tutor, r.User)).ToList();
    }

    public async Task<TutorCandidate?> GetTutorAsync(long tutorUserId, CancellationToken cancellationToken = default)
    {
        var row = await (
                from t in db.TutorProfiles.AsNoTracking()
                join u in db.Users.AsNoTracking() on t.UserId equals u.Id
                where t.UserId == tutorUserId
                select new { Tutor = t, User = u })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : ToCandidate(row.Tutor, row.User);
    }

    public async Task<IReadOnlyDictionary<long, TutorCandidate>> GetTutorsAsync(
        IReadOnlyCollection<long> tutorUserIds, CancellationToken cancellationToken = default)
    {
        if (tutorUserIds.Count == 0) return new Dictionary<long, TutorCandidate>();

        var ids = tutorUserIds.Distinct().ToList();
        var rows = await (
                from t in db.TutorProfiles.AsNoTracking()
                join u in db.Users.IgnoreQueryFilters().AsNoTracking() on t.UserId equals u.Id
                where ids.Contains(t.UserId)
                select new { Tutor = t, User = u })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.Tutor.UserId, r => ToCandidate(r.Tutor, r.User));
    }

    public async Task<IReadOnlyList<long>> GetActiveUserIdsAsync(string? role, CancellationToken cancellationToken = default) =>
        await db.Users.AsNoTracking()
            .Where(u => u.AccountStatus == AccountStatuses.Active && (role == null || u.Role == role))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

    public async Task<UserStats> GetUserStatsAsync(CancellationToken cancellationToken = default)
    {
        var users = await db.Users.AsNoTracking().Select(u => new { u.Role, u.CreatedAt, u.Address }).ToListAsync(cancellationToken);
        var tutors = await db.TutorProfiles.AsNoTracking().Select(t => new { t.IsKycVerified, t.KycStatus }).ToListAsync(cancellationToken);

        // Heatmap khu vực (FR-DASH-ADMIN-02): suy ra quận từ địa chỉ dạng "..., Quận X, Đà Nẵng".
        static string District(string? address)
        {
            if (string.IsNullOrWhiteSpace(address)) return "Chưa cập nhật";
            var part = address.Split(',').Select(x => x.Trim())
                .FirstOrDefault(x => x.StartsWith("Quận", StringComparison.OrdinalIgnoreCase) || x.StartsWith("Huyện", StringComparison.OrdinalIgnoreCase));
            return part ?? "Khác";
        }

        return new UserStats(
            users.Count,
            users.Count(u => u.Role == Roles.Tutor),
            users.Count(u => u.Role == Roles.Student),
            users.Count(u => u.Role == Roles.Admin),
            tutors.Count(t => t.IsKycVerified),
            tutors.Count(t => t.KycStatus == KycStatus.Pending),
            users.GroupBy(u => u.CreatedAt.ToString("yyyy-MM")).ToDictionary(g => g.Key, g => g.Count()),
            users.GroupBy(u => District(u.Address)).ToDictionary(g => g.Key, g => g.Count()));
    }

    private static TutorCandidate ToCandidate(TutorProfile t, UserProfile u) => new(
        u.Id, u.FullName, u.AvatarUrl, u.Gender?.ToString(), u.Bio, u.Address, u.Latitude, u.Longitude,
        t.ExperienceYears, t.TeachingFee, t.RatingAvg, t.TotalReviews, t.ResponseRate, t.TrustedBadge, t.IsKycVerified,
        t.TeachingMode.ToString(), t.EducationLevel, t.University, t.Major,
        t.Subjects.Select(s => s.SubjectId).ToList());
}
