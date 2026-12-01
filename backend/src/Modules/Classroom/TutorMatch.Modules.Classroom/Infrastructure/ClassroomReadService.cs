using Microsoft.EntityFrameworkCore;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Classroom.Application;
using TutorMatch.Modules.Classroom.Domain;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.SharedKernel.Paging;

namespace TutorMatch.Modules.Classroom.Infrastructure;

/// <summary>Phía đọc (CQRS). Tên người dùng/môn học lấy theo lô qua contract Profiles, Catalog.</summary>
internal sealed class ClassroomReadService(ClassroomDbContext db, IProfilesModuleApi profiles, ICatalogModuleApi catalog)
    : IClassroomReadService
{
    public async Task<IReadOnlyList<ClassSummaryDto>> GetClassesForUserAsync(long userId, CancellationToken cancellationToken)
    {
        var classes = await db.Classes.AsNoTracking()
            .Where(c => c.TutorUserId == userId || c.StudentUserId == userId)
            .ToListAsync(cancellationToken);

        // Lớp đang hoạt động lên trước, sau đó lớp mới nhất.
        var ordered = classes
            .OrderBy(c => c.Status is ClassStatus.Trial or ClassStatus.Pending ? 0 : c.Status == ClassStatus.Active ? 1 : 2)
            .ThenByDescending(c => c.CreatedAt)
            .ToList();
        return await ToSummariesAsync(ordered, cancellationToken);
    }

    public async Task<ClassDetailDto?> GetClassDetailAsync(long classId, CancellationToken cancellationToken)
    {
        var tutorClass = await db.Classes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == classId, cancellationToken);
        if (tutorClass is null) return null;

        var summary = (await ToSummariesAsync([tutorClass], cancellationToken))[0];
        var sessions = tutorClass.Sessions.OrderBy(s => s.StartTime).Select(ToSessionDto).ToList();
        return new ClassDetailDto(summary, tutorClass.ScheduleNote, sessions);
    }

    public async Task<IReadOnlyList<ScheduleItemDto>> GetScheduleAsync(long userId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var rows = await (
                from s in db.Sessions.AsNoTracking()
                join c in db.Classes.AsNoTracking().IgnoreAutoIncludes() on s.ClassId equals c.Id
                where (c.TutorUserId == userId || c.StudentUserId == userId) && s.StartTime >= fromUtc && s.StartTime < toUtc
                orderby s.StartTime
                select new { Session = s, Class = c })
            .ToListAsync(cancellationToken);

        var counterpartIds = rows.Select(r => r.Class.TutorUserId == userId ? r.Class.StudentUserId : r.Class.TutorUserId).ToList();
        var users = await profiles.GetUsersAsync(counterpartIds, cancellationToken);
        var subjects = await SubjectNamesAsync(rows.Select(r => r.Class.SubjectId), cancellationToken);

        return rows.Select(r =>
        {
            var counterpart = r.Class.TutorUserId == userId ? r.Class.StudentUserId : r.Class.TutorUserId;
            return new ScheduleItemDto(
                r.Session.Id, r.Class.Id, subjects.GetValueOrDefault(r.Class.SubjectId, "Môn học"), Person(users, counterpart),
                r.Class.TeachingMode, r.Class.Address, r.Session.StartTime, r.Session.EndTime, r.Session.Status.ToString(),
                r.Session.MakeupOfSessionId is not null, r.Class.Status.ToString());
        }).ToList();
    }

    public async Task<PagedResult<ClassSummaryDto>> GetClassesForAdminAsync(string? status, PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Classes.AsNoTracking();
        if (Enum.TryParse<ClassStatus>(status, true, out var s)) query = query.Where(c => c.Status == s);

        var total = await query.CountAsync(cancellationToken);
        var classes = await query.OrderByDescending(c => c.CreatedAt).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<ClassSummaryDto>(await ToSummariesAsync(classes, cancellationToken), page.Page, page.PageSize, total);
    }

    // ------------------------------------------------------------------
    private async Task<IReadOnlyList<ClassSummaryDto>> ToSummariesAsync(IReadOnlyList<TutorClass> classes, CancellationToken cancellationToken)
    {
        var users = await profiles.GetUsersAsync(classes.SelectMany(c => new[] { c.TutorUserId, c.StudentUserId }).ToList(), cancellationToken);
        var subjects = await SubjectNamesAsync(classes.Select(c => c.SubjectId), cancellationToken);
        var now = DateTime.UtcNow;

        return classes.Select(c =>
        {
            var next = c.Sessions.Where(s => s.Status == SessionStatus.Upcoming && s.EndTime > now).MinBy(s => s.StartTime);
            return new ClassSummaryDto(
                c.Id, c.SubjectId, subjects.GetValueOrDefault(c.SubjectId, "Môn học"), Person(users, c.TutorUserId),
                Person(users, c.StudentUserId), c.TuitionFee, c.TeachingMode, c.Address, c.Status.ToString(), c.TrialSessions,
                c.SourceType, c.StartDate, c.EndDate, c.CreatedAt, c.ConfirmedAt, c.CancelReason,
                c.Sessions.Count(s => s.Status != SessionStatus.Cancelled),
                c.Sessions.Count(s => s.Status == SessionStatus.Completed),
                next is null ? null : ToSessionDto(next));
        }).ToList();
    }

    private static SessionDto ToSessionDto(ClassSession s) =>
        new(s.Id, s.ClassId, s.StartTime, s.EndTime, s.Status.ToString(), s.Note, s.MakeupOfSessionId is not null, s.MakeupOfSessionId, s.CancelReason);

    private async Task<Dictionary<long, string>> SubjectNamesAsync(IEnumerable<long> ids, CancellationToken cancellationToken) =>
        (await catalog.GetSubjectsAsync(ids.Distinct().ToList(), cancellationToken)).ToDictionary(s => s.Id, s => s.Name);

    private static PersonDto Person(IReadOnlyDictionary<long, UserSummary> users, long id) =>
        users.TryGetValue(id, out var u) ? new PersonDto(u.Id, u.FullName, u.AvatarUrl) : new PersonDto(id, $"Người dùng #{id}", null);
}
