using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Profiles.Application;
using TutorMatch.Modules.Profiles.Domain;

namespace TutorMatch.Modules.Profiles.Infrastructure;

internal sealed class ProfilesDbContext(DbContextOptions<ProfilesDbContext> options)
    : ModuleDbContext(options), IProfilesUnitOfWork
{
    protected override string Schema => ProfilesModule.SchemaName;

    public DbSet<UserProfile> Users => Set<UserProfile>();

    public DbSet<TutorProfile> TutorProfiles => Set<TutorProfile>();

    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();

    public DbSet<AdminProfile> AdminProfiles => Set<AdminProfile>();

    public DbSet<KycDocument> KycDocuments => Set<KycDocument>();
}

internal sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("users");
        // Khoá chính dùng chung với identity.accounts.id → không tự tăng.
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Email).HasMaxLength(255).IsRequired();
        builder.Property(u => u.Phone).HasMaxLength(20).IsRequired();
        builder.Property(u => u.Role).HasMaxLength(20).IsRequired();
        builder.Property(u => u.AccountStatus).HasMaxLength(20).IsRequired();
        builder.Property(u => u.FullName).HasMaxLength(UserProfile.FullNameMaxLength).IsRequired();
        builder.Property(u => u.AvatarUrl).HasMaxLength(1000);
        builder.Property(u => u.Address).HasMaxLength(500);
        builder.Property(u => u.Latitude).HasPrecision(10, 7);
        builder.Property(u => u.Longitude).HasPrecision(10, 7);
        builder.HasIndex(u => new { u.Role, u.AccountStatus });
        builder.HasIndex(u => u.Email);
    }
}

internal sealed class TutorProfileConfiguration : IEntityTypeConfiguration<TutorProfile>
{
    public void Configure(EntityTypeBuilder<TutorProfile> builder)
    {
        builder.ToTable("tutor_profiles");
        builder.HasIndex(t => t.UserId).IsUnique();
        builder.HasOne<UserProfile>().WithOne().HasForeignKey<TutorProfile>(t => t.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(t => t.RatingAvg).HasPrecision(3, 2);
        builder.Property(t => t.ResponseRate).HasPrecision(5, 2);
        builder.Property(t => t.EducationLevel).HasMaxLength(255);
        builder.Property(t => t.University).HasMaxLength(255);
        builder.Property(t => t.Major).HasMaxLength(255);
        builder.Property(t => t.KycRejectReason).HasMaxLength(1000);
        builder.HasIndex(t => t.KycStatus);

        builder.OwnsMany(t => t.Subjects, s =>
        {
            s.ToTable("tutor_subjects");
            s.WithOwner().HasForeignKey("TutorProfileId");
            s.HasKey("TutorProfileId", nameof(ProfileSubject.SubjectId));
            // SubjectId là Id môn học bên Catalog, không phải cột tự tăng.
            s.Property(x => x.SubjectId).ValueGeneratedNever();
            s.HasIndex(x => x.SubjectId);
        });
        builder.Navigation(t => t.Subjects).HasField("_subjects");
    }
}

internal sealed class StudentProfileConfiguration : IEntityTypeConfiguration<StudentProfile>
{
    public void Configure(EntityTypeBuilder<StudentProfile> builder)
    {
        builder.ToTable("student_profiles");
        builder.HasIndex(s => s.UserId).IsUnique();
        builder.HasOne<UserProfile>().WithOne().HasForeignKey<StudentProfile>(s => s.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(s => s.Grade).HasMaxLength(50).IsRequired();
        builder.Property(s => s.ParentName).HasMaxLength(255);
        builder.Property(s => s.ParentPhone).HasMaxLength(20);

        builder.OwnsMany(s => s.Subjects, sub =>
        {
            sub.ToTable("student_subjects");
            sub.WithOwner().HasForeignKey("StudentProfileId");
            sub.HasKey("StudentProfileId", nameof(ProfileSubject.SubjectId));
            sub.Property(x => x.SubjectId).ValueGeneratedNever();
        });
        builder.Navigation(s => s.Subjects).HasField("_subjects");
    }
}

internal sealed class AdminProfileConfiguration : IEntityTypeConfiguration<AdminProfile>
{
    public void Configure(EntityTypeBuilder<AdminProfile> builder)
    {
        builder.ToTable("admin_profiles");
        builder.HasIndex(a => a.UserId).IsUnique();
        builder.HasOne<UserProfile>().WithOne().HasForeignKey<AdminProfile>(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(a => a.Department).HasMaxLength(100);
    }
}

internal sealed class KycDocumentConfiguration : IEntityTypeConfiguration<KycDocument>
{
    public void Configure(EntityTypeBuilder<KycDocument> builder)
    {
        builder.ToTable("kyc_documents");
        builder.HasOne<UserProfile>().WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(d => d.FileUrl).HasMaxLength(1000).IsRequired();
        builder.Property(d => d.FileName).HasMaxLength(255).IsRequired();
        builder.Property(d => d.AdminNote).HasMaxLength(1000);
        builder.HasIndex(d => new { d.UserId, d.Status });
    }
}

// ---------------- Repositories ----------------
internal sealed class UserProfileRepository(ProfilesDbContext context)
    : EfRepository<UserProfile, ProfilesDbContext>(context), IUserProfileRepository
{
    public Task<bool> ExistsAsync(long id, CancellationToken cancellationToken) =>
        Set.IgnoreQueryFilters().AnyAsync(u => u.Id == id, cancellationToken);
}

internal sealed class TutorProfileRepository(ProfilesDbContext context)
    : EfRepository<TutorProfile, ProfilesDbContext>(context), ITutorProfileRepository
{
    public Task<TutorProfile?> GetByUserIdAsync(long userId, CancellationToken cancellationToken) =>
        Set.FirstOrDefaultAsync(t => t.UserId == userId, cancellationToken);
}

internal sealed class StudentProfileRepository(ProfilesDbContext context)
    : EfRepository<StudentProfile, ProfilesDbContext>(context), IStudentProfileRepository
{
    public Task<StudentProfile?> GetByUserIdAsync(long userId, CancellationToken cancellationToken) =>
        Set.FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
}

internal sealed class AdminProfileRepository(ProfilesDbContext context)
    : EfRepository<AdminProfile, ProfilesDbContext>(context), IAdminProfileRepository
{
    public Task<bool> ExistsForUserAsync(long userId, CancellationToken cancellationToken) =>
        Set.AnyAsync(a => a.UserId == userId, cancellationToken);
}

internal sealed class KycDocumentRepository(ProfilesDbContext context)
    : EfRepository<KycDocument, ProfilesDbContext>(context), IKycDocumentRepository
{
    public async Task<IReadOnlyList<KycDocument>> GetForTutorAsync(
        long userId, KycDocumentStatus? status, CancellationToken cancellationToken) =>
        await Set.Where(d => d.UserId == userId && (status == null || d.Status == status))
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken);
}
