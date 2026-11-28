using TutorMatch.Modules.Catalog.Domain;
using TutorMatch.SharedKernel.Persistence;

namespace TutorMatch.Modules.Catalog.Application;

/// <summary>Unit of Work riêng của module Catalog (= CatalogDbContext).</summary>
internal interface ICatalogUnitOfWork : IUnitOfWork;

internal interface ISubjectCategoryRepository : IRepository<SubjectCategory>
{
    Task<bool> NameExistsAsync(string name, long? excludeId, CancellationToken cancellationToken);
}

internal interface ISubjectRepository : IRepository<Subject>
{
    Task<bool> NameExistsAsync(string name, long? excludeId, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, long? excludeId, CancellationToken cancellationToken);

    Task<bool> AnyInCategoryAsync(long categoryId, CancellationToken cancellationToken);
}

/// <summary>
/// CQRS — phía đọc: truy vấn trả thẳng DTO (projection, AsNoTracking), không đi qua Aggregate.
/// </summary>
internal interface ICatalogReadService
{
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeDisabled, CancellationToken cancellationToken);

    Task<CategoryDto?> GetCategoryAsync(long id, CancellationToken cancellationToken);

    Task<IReadOnlyList<SubjectDto>> GetSubjectsAsync(SubjectFilter filter, CancellationToken cancellationToken);

    Task<SubjectDto?> GetSubjectAsync(long id, CancellationToken cancellationToken);

    Task<IReadOnlyList<GradeLevelDto>> GetGradeLevelsAsync(CancellationToken cancellationToken);
}

internal sealed record SubjectFilter(long? CategoryId, string? Search, bool IncludeDisabled);

internal sealed record CategoryDto(long Id, string Name, string? Description, string IconName, string Status, int SubjectCount);

internal sealed record SubjectDto(
    long Id,
    long CategoryId,
    string CategoryName,
    string Name,
    string Code,
    string? Description,
    string Status,
    int TutorCount);

internal sealed record GradeLevelDto(long Id, string Name, int SortOrder);
