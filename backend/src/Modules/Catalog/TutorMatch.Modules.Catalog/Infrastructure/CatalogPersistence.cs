using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Catalog.Application;
using TutorMatch.Modules.Catalog.Domain;

namespace TutorMatch.Modules.Catalog.Infrastructure;

internal sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options)
    : ModuleDbContext(options), ICatalogUnitOfWork
{
    protected override string Schema => CatalogModule.SchemaName;

    public DbSet<SubjectCategory> Categories => Set<SubjectCategory>();

    public DbSet<Subject> Subjects => Set<Subject>();

    public DbSet<GradeLevel> GradeLevels => Set<GradeLevel>();
}

internal sealed class SubjectCategoryConfiguration : IEntityTypeConfiguration<SubjectCategory>
{
    public void Configure(EntityTypeBuilder<SubjectCategory> builder)
    {
        builder.ToTable("subject_categories");
        builder.Property(c => c.Name).HasMaxLength(SubjectCategory.NameMaxLength).IsRequired();
        builder.Property(c => c.IconName).HasMaxLength(SubjectCategory.IconMaxLength).IsRequired();
        // UNIQUE chỉ trên bản ghi chưa xoá mềm (cho phép tạo lại tên đã xoá).
        builder.HasIndex(c => c.Name).IsUnique().HasFilter("[deleted_at] IS NULL");
    }
}

internal sealed class SubjectConfiguration : IEntityTypeConfiguration<Subject>
{
    public void Configure(EntityTypeBuilder<Subject> builder)
    {
        builder.ToTable("subjects");
        builder.Property(s => s.Name).HasMaxLength(Subject.NameMaxLength).IsRequired();
        builder.Property(s => s.Code).HasMaxLength(Subject.CodeMaxLength).IsRequired();
        builder.HasIndex(s => s.Name).IsUnique().HasFilter("[deleted_at] IS NULL");
        builder.HasIndex(s => s.Code).IsUnique().HasFilter("[deleted_at] IS NULL");

        // FK thật vì cùng module: subjects.category_id → subject_categories.id
        builder.HasOne<SubjectCategory>().WithMany().HasForeignKey(s => s.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class GradeLevelConfiguration : IEntityTypeConfiguration<GradeLevel>
{
    public void Configure(EntityTypeBuilder<GradeLevel> builder)
    {
        builder.ToTable("grade_levels");
        builder.Property(g => g.Name).HasMaxLength(50).IsRequired();
        builder.HasIndex(g => g.Name).IsUnique();
    }
}

// ---------------- Repositories ----------------
internal sealed class SubjectCategoryRepository(CatalogDbContext context)
    : EfRepository<SubjectCategory, CatalogDbContext>(context), ISubjectCategoryRepository
{
    public Task<bool> NameExistsAsync(string name, long? excludeId, CancellationToken cancellationToken) =>
        Set.AnyAsync(c => c.Name == name && (excludeId == null || c.Id != excludeId), cancellationToken);
}

internal sealed class SubjectRepository(CatalogDbContext context)
    : EfRepository<Subject, CatalogDbContext>(context), ISubjectRepository
{
    public Task<bool> NameExistsAsync(string name, long? excludeId, CancellationToken cancellationToken) =>
        Set.AnyAsync(s => s.Name == name && (excludeId == null || s.Id != excludeId), cancellationToken);

    public Task<bool> CodeExistsAsync(string code, long? excludeId, CancellationToken cancellationToken) =>
        Set.AnyAsync(s => s.Code == code && (excludeId == null || s.Id != excludeId), cancellationToken);

    public Task<bool> AnyInCategoryAsync(long categoryId, CancellationToken cancellationToken) =>
        Set.AnyAsync(s => s.CategoryId == categoryId, cancellationToken);
}
