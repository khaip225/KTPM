using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Classroom.Application;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Classroom.Domain;

namespace TutorMatch.Modules.Classroom.Infrastructure;

internal sealed class ClassroomDbContext(DbContextOptions<ClassroomDbContext> options)
    : ModuleDbContext(options), IClassroomUnitOfWork
{
    protected override string Schema => ClassroomModule.SchemaName;

    public DbSet<TutorClass> Classes => Set<TutorClass>();

    public DbSet<ClassSession> Sessions => Set<ClassSession>();
}

internal sealed class TutorClassConfiguration : IEntityTypeConfiguration<TutorClass>
{
    public void Configure(EntityTypeBuilder<TutorClass> builder)
    {
        builder.ToTable("classes");
        builder.Property(c => c.SourceType).HasMaxLength(20).IsRequired();
        builder.Property(c => c.TeachingMode).HasMaxLength(20).IsRequired();
        builder.Property(c => c.Address).HasMaxLength(500);
        builder.Property(c => c.ScheduleNote).HasMaxLength(500);
        builder.Property(c => c.CancelReason).HasMaxLength(500);
        // Mỗi lần ghép cặp chỉ sinh đúng 1 lớp (event phát lại cũng không trùng).
        builder.HasIndex(c => new { c.SourceType, c.SourceId }).IsUnique();
        builder.HasIndex(c => new { c.TutorUserId, c.Status });
        builder.HasIndex(c => new { c.StudentUserId, c.Status });

        builder.HasMany(c => c.Sessions).WithOne().HasForeignKey(s => s.ClassId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Sessions).HasField("_sessions").AutoInclude();
    }
}

internal sealed class ClassSessionConfiguration : IEntityTypeConfiguration<ClassSession>
{
    public void Configure(EntityTypeBuilder<ClassSession> builder)
    {
        builder.ToTable("schedules");
        builder.Property(s => s.Note).HasMaxLength(500);
        builder.Property(s => s.CancelReason).HasMaxLength(500);
        builder.Ignore(s => s.Slot);
        builder.Ignore(s => s.IsMakeup);
        builder.HasIndex(s => new { s.ClassId, s.StartTime });
        builder.HasIndex(s => new { s.Status, s.StartTime });
    }
}

// ---------------- Repository ----------------
internal sealed class ClassRepository(ClassroomDbContext context)
    : EfRepository<TutorClass, ClassroomDbContext>(context), IClassRepository
{
    private static readonly ClassStatus[] OpenStatuses = [ClassStatus.Pending, ClassStatus.Trial, ClassStatus.Active];

    public Task<bool> ExistsForSourceAsync(string sourceType, long sourceId, CancellationToken cancellationToken) =>
        Set.AnyAsync(c => c.SourceType == sourceType && c.SourceId == sourceId, cancellationToken);

    public async Task<bool> TutorHasConflictAsync(
        long tutorUserId, IReadOnlyList<TimeSlot> slots, long excludeClassId, CancellationToken cancellationToken)
    {
        if (slots.Count == 0) return false;

        var windowStart = slots.Min(s => s.Start);
        var windowEnd = slots.Max(s => s.End);

        // Lấy các buổi dạy khác của gia sư trong khoảng thời gian liên quan rồi so trùng trong bộ nhớ.
        var busy = await (
                from s in Context.Sessions.AsNoTracking()
                join c in Context.Classes.AsNoTracking() on s.ClassId equals c.Id
                where c.TutorUserId == tutorUserId && c.Id != excludeClassId && OpenStatuses.Contains(c.Status)
                      && s.Status == SessionStatus.Upcoming && s.StartTime < windowEnd && s.EndTime > windowStart
                select new { s.StartTime, s.EndTime })
            .ToListAsync(cancellationToken);

        return busy.Any(b => slots.Any(slot => slot.Overlaps(new TimeSlot(b.StartTime, b.EndTime))));
    }

    public async Task<IReadOnlyList<TutorClass>> GetWithDueRemindersAsync(DateTime now, CancellationToken cancellationToken)
    {
        var dayAhead = now.AddDays(1);
        var halfHourAhead = now.AddMinutes(30);
        return await Set
            .Where(c => OpenStatuses.Contains(c.Status) && c.Sessions.Any(s =>
                s.Status == SessionStatus.Upcoming && s.StartTime > now &&
                ((s.StartTime <= dayAhead && s.Reminder1DaySentAt == null) ||
                 (s.StartTime <= halfHourAhead && s.Reminder30MinSentAt == null))))
            .Take(200)
            .ToListAsync(cancellationToken);
    }
}

/// <summary>Contract công khai cho module khác (Chat BR-01, Reviews).</summary>
internal sealed class ClassroomModuleApi(ClassroomDbContext db) : IClassroomModuleApi
{
    private const int VietnamOffsetHours = 7;

    public Task<bool> HaveActiveClassAsync(long tutorUserId, long studentUserId, CancellationToken cancellationToken = default) =>
        db.Classes.AsNoTracking().AnyAsync(
            c => c.TutorUserId == tutorUserId && c.StudentUserId == studentUserId && c.Status == ClassStatus.Active, cancellationToken);

    public async Task<ClassInfo?> GetClassAsync(long classId, CancellationToken cancellationToken = default) =>
        await db.Classes.AsNoTracking().IgnoreAutoIncludes().Where(c => c.Id == classId)
            .Select(c => new ClassInfo(c.Id, c.TutorUserId, c.StudentUserId, c.SubjectId, c.Status.ToString(), c.TuitionFee, c.ConfirmedAt))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> CountSessionsAsync(long classId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default) =>
        db.Sessions.AsNoTracking().CountAsync(
            s => s.ClassId == classId && s.Status != SessionStatus.Cancelled && s.StartTime >= fromUtc && s.StartTime < toUtc, cancellationToken);

    public async Task<IReadOnlyList<ClassInfo>> GetClassesOfTutorAsync(long tutorUserId, CancellationToken cancellationToken = default) =>
        await db.Classes.AsNoTracking().IgnoreAutoIncludes().Where(c => c.TutorUserId == tutorUserId)
            .Select(c => new ClassInfo(c.Id, c.TutorUserId, c.StudentUserId, c.SubjectId, c.Status.ToString(), c.TuitionFee, c.ConfirmedAt))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ClassInfo>> GetClassesOfStudentAsync(long studentUserId, CancellationToken cancellationToken = default) =>
        await db.Classes.AsNoTracking().IgnoreAutoIncludes().Where(c => c.StudentUserId == studentUserId)
            .Select(c => new ClassInfo(c.Id, c.TutorUserId, c.StudentUserId, c.SubjectId, c.Status.ToString(), c.TuitionFee, c.ConfirmedAt))
            .ToListAsync(cancellationToken);

    public async Task<ClassroomStats> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var classes = await db.Classes.AsNoTracking().IgnoreAutoIncludes()
            .Select(c => new { c.Status, c.SubjectId, c.CreatedAt }).ToListAsync(cancellationToken);
        var sessionStarts = await db.Sessions.AsNoTracking().Where(s => s.Status != SessionStatus.Cancelled)
            .Select(s => s.StartTime).ToListAsync(cancellationToken);

        return new ClassroomStats(
            classes.Count,
            classes.GroupBy(c => c.Status.ToString()).ToDictionary(g => g.Key, g => g.Count()),
            classes.Where(c => c.Status == ClassStatus.Active).GroupBy(c => c.SubjectId).ToDictionary(g => g.Key, g => g.Count()),
            sessionStarts.GroupBy(t => (t.Hour + VietnamOffsetHours) % 24).ToDictionary(g => g.Key, g => g.Count()),
            classes.GroupBy(c => c.CreatedAt.ToString("yyyy-MM")).ToDictionary(g => g.Key, g => g.Count()));
    }

    public async Task<TutorTeachingStats> GetTutorStatsAsync(long tutorUserId, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var classes = await db.Classes.AsNoTracking().Where(c => c.TutorUserId == tutorUserId).ToListAsync(cancellationToken);
        var running = classes.Where(c => c.Status is ClassStatus.Active or ClassStatus.Trial or ClassStatus.Pending).ToList();
        var sessions = classes.SelectMany(c => c.Sessions.Select(s => (Class: c, Session: s))).ToList();

        // "Hôm nay" theo giờ Việt Nam
        var localToday = nowUtc.AddHours(VietnamOffsetHours).Date;
        var dayStart = localToday.AddHours(-VietnamOffsetHours);
        var dayEnd = dayStart.AddDays(1);

        return new TutorTeachingStats(
            running.Select(c => c.StudentUserId).Distinct().Count(),
            running.Count,
            classes.Count,
            sessions.Where(x => x.Session.StartTime >= dayStart && x.Session.StartTime < dayEnd)
                .OrderBy(x => x.Session.StartTime)
                .Select(x => new TodaySession(x.Session.Id, x.Class.Id, x.Class.StudentUserId, x.Class.SubjectId,
                    x.Session.StartTime, x.Session.EndTime, x.Session.Status.ToString()))
                .ToList(),
            sessions.Where(x => x.Session.Status == SessionStatus.Completed)
                .GroupBy(x => x.Session.StartTime.AddHours(VietnamOffsetHours).ToString("yyyy-MM"))
                .ToDictionary(g => g.Key, g => Math.Round((decimal)g.Sum(x => (x.Session.EndTime - x.Session.StartTime).TotalHours), 1)),
            sessions.Count(x => x.Session.Status == SessionStatus.Completed),
            sessions.Count(x => x.Session.Status == SessionStatus.Cancelled),
            sessions.Where(x => x.Session.Status != SessionStatus.Cancelled)
                .GroupBy(x => (x.Session.StartTime.Hour + VietnamOffsetHours) % 24).ToDictionary(g => g.Key, g => g.Count()));
    }
}
