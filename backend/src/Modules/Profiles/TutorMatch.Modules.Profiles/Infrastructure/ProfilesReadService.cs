using Microsoft.EntityFrameworkCore;
using TutorMatch.Modules.Catalog.Contracts;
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
}
