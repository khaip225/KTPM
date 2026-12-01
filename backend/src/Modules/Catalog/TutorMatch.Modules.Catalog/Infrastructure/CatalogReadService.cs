using Microsoft.EntityFrameworkCore;
using TutorMatch.Modules.Catalog.Application;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Catalog.Domain;

namespace TutorMatch.Modules.Catalog.Infrastructure;

/// <summary>Phía đọc (CQRS): projection thẳng sang DTO, AsNoTracking để nhẹ và nhanh.</summary>
internal sealed class CatalogReadService(CatalogDbContext db) : ICatalogReadService
{
    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeDisabled, CancellationToken cancellationToken) =>
        await Project(db.Categories.AsNoTracking()
                .Where(c => includeDisabled || c.Status == CatalogStatus.Active)
                .OrderBy(c => c.Name))
            .ToListAsync(cancellationToken);

    public Task<CategoryDto?> GetCategoryAsync(long id, CancellationToken cancellationToken) =>
        Project(db.Categories.AsNoTracking().Where(c => c.Id == id)).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<SubjectDto>> GetSubjectsAsync(SubjectFilter filter, CancellationToken cancellationToken)
    {
        var subjects = db.Subjects.AsNoTracking();

        if (!filter.IncludeDisabled)
            subjects = subjects.Where(s => s.Status == CatalogStatus.Active);
        if (filter.CategoryId is { } categoryId)
            subjects = subjects.Where(s => s.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            subjects = subjects.Where(s => s.Name.Contains(term) || s.Code.Contains(term));
        }

        return await Project(subjects.OrderBy(s => s.Name)).ToListAsync(cancellationToken);
    }

    public Task<SubjectDto?> GetSubjectAsync(long id, CancellationToken cancellationToken) =>
        Project(db.Subjects.AsNoTracking().Where(s => s.Id == id)).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<GradeLevelDto>> GetGradeLevelsAsync(CancellationToken cancellationToken) =>
        await db.GradeLevels.AsNoTracking()
            .OrderBy(g => g.SortOrder)
            .Select(g => new GradeLevelDto(g.Id, g.Name, g.SortOrder))
            .ToListAsync(cancellationToken);

    private IQueryable<CategoryDto> Project(IQueryable<SubjectCategory> categories) =>
        categories
            .Select(c => new CategoryDto(
                c.Id, c.Name, c.Description, c.IconName, c.Status.ToString(),
                db.Subjects.Count(s => s.CategoryId == c.Id)));

    private IQueryable<SubjectDto> Project(IQueryable<Subject> subjects) =>
        from s in subjects
        join c in db.Categories.AsNoTracking() on s.CategoryId equals c.Id
        select new SubjectDto(s.Id, s.CategoryId, c.Name, s.Name, s.Code, s.Description, s.Status.ToString(), 0);
}

/// <summary>Hiện thực contract công khai cho module khác.</summary>
internal sealed class CatalogModuleApi(CatalogDbContext db) : ICatalogModuleApi
{
    public async Task<IReadOnlyList<SubjectSummary>> GetSubjectsAsync(
        IReadOnlyCollection<long> subjectIds, CancellationToken cancellationToken = default)
    {
        if (subjectIds.Count == 0) return [];

        return await db.Subjects.AsNoTracking()
            .Where(s => subjectIds.Contains(s.Id))
            .Select(s => new SubjectSummary(s.Id, s.Name, s.Code, s.CategoryId, s.Status == CatalogStatus.Active))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SubjectSummary>> GetSubjectsByCodesAsync(
        IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default)
    {
        if (codes.Count == 0) return [];

        var normalized = codes.Select(Subject.NormalizeCode).ToList();
        return await db.Subjects.AsNoTracking()
            .Where(s => normalized.Contains(s.Code))
            .Select(s => new SubjectSummary(s.Id, s.Name, s.Code, s.CategoryId, s.Status == CatalogStatus.Active))
            .ToListAsync(cancellationToken);
    }
}
