using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Matching.Application;
using TutorMatch.Modules.Matching.Domain;

namespace TutorMatch.Modules.Matching.Infrastructure;

internal sealed class MatchingDbContext(DbContextOptions<MatchingDbContext> options)
    : ModuleDbContext(options), IMatchingUnitOfWork
{
    protected override string Schema => MatchingModule.SchemaName;

    public DbSet<StudentPost> Posts => Set<StudentPost>();

    public DbSet<TutorApplication> Applications => Set<TutorApplication>();

    public DbSet<ClassRequest> ClassRequests => Set<ClassRequest>();

    public DbSet<MatchingLog> MatchingLogs => Set<MatchingLog>();
}

internal sealed class StudentPostConfiguration : IEntityTypeConfiguration<StudentPost>
{
    public void Configure(EntityTypeBuilder<StudentPost> builder)
    {
        builder.ToTable("student_posts");
        builder.Property(p => p.Title).HasMaxLength(StudentPost.TitleMaxLength).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(4000).IsRequired();
        builder.Property(p => p.ScheduleNote).HasMaxLength(500);
        builder.Property(p => p.GradeLevel).HasMaxLength(50);
        builder.Property(p => p.Address).HasMaxLength(500);
        builder.Property(p => p.ModerationNote).HasMaxLength(1000);
        builder.Property(p => p.Latitude).HasPrecision(10, 7);
        builder.Property(p => p.Longitude).HasPrecision(10, 7);
        builder.HasIndex(p => new { p.Status, p.SubjectId, p.CreatedAt });
        builder.HasIndex(p => p.StudentUserId);

        builder.HasMany(p => p.Applications).WithOne().HasForeignKey(a => a.PostId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Applications).HasField("_applications").AutoInclude();
    }
}

internal sealed class TutorApplicationConfiguration : IEntityTypeConfiguration<TutorApplication>
{
    public void Configure(EntityTypeBuilder<TutorApplication> builder)
    {
        builder.ToTable("tutor_applications");
        builder.Property(a => a.Message).HasMaxLength(1000);
        builder.HasIndex(a => new { a.TutorUserId, a.Status });
        builder.HasIndex(a => new { a.PostId, a.TutorUserId });
    }
}

internal sealed class ClassRequestConfiguration : IEntityTypeConfiguration<ClassRequest>
{
    public void Configure(EntityTypeBuilder<ClassRequest> builder)
    {
        builder.ToTable("class_requests");
        builder.Property(r => r.Message).HasMaxLength(1000);
        builder.Property(r => r.ProposedSchedule).HasMaxLength(500);
        builder.Property(r => r.Address).HasMaxLength(500);
        builder.Property(r => r.RejectReason).HasMaxLength(500);
        builder.HasIndex(r => new { r.TutorUserId, r.Status });
        builder.HasIndex(r => new { r.StudentUserId, r.Status });
    }
}

internal sealed class MatchingLogConfiguration : IEntityTypeConfiguration<MatchingLog>
{
    public void Configure(EntityTypeBuilder<MatchingLog> builder)
    {
        builder.ToTable("ai_matching_logs");
        foreach (var p in new[] { "MatchingScore", "DistanceScore", "FeeScore", "RatingScore", "ResponseScore", "ExperienceScore" })
            builder.Property(p).HasPrecision(5, 2);
        builder.HasIndex(l => new { l.PostId, l.CreatedAt });
    }
}

// ---------------- Repositories ----------------
internal sealed class StudentPostRepository(MatchingDbContext context)
    : EfRepository<StudentPost, MatchingDbContext>(context), IStudentPostRepository
{
    public async Task<IReadOnlyList<StudentPost>> GetExpirableAsync(DateTime now, int batchSize, CancellationToken cancellationToken) =>
        await Set.Where(p => p.Status == PostStatus.Open && p.ExpiresAt <= now && !p.Applications.Any())
            .OrderBy(p => p.ExpiresAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
}

internal sealed class ClassRequestRepository(MatchingDbContext context)
    : EfRepository<ClassRequest, MatchingDbContext>(context), IClassRequestRepository
{
    public Task<bool> HasPendingAsync(long studentUserId, long tutorUserId, CancellationToken cancellationToken) =>
        Set.AnyAsync(r => r.StudentUserId == studentUserId && r.TutorUserId == tutorUserId && r.Status == ClassRequestStatus.Pending,
            cancellationToken);
}

internal sealed class MatchingLogRepository(MatchingDbContext context)
    : EfRepository<MatchingLog, MatchingDbContext>(context), IMatchingLogRepository;
