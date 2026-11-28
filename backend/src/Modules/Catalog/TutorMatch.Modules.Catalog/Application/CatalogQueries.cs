using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Catalog.Application;

internal sealed record GetCategoriesQuery(bool IncludeDisabled) : IQuery<IReadOnlyList<CategoryDto>>;

internal sealed class GetCategoriesHandler(ICatalogReadService reads)
    : IQueryHandler<GetCategoriesQuery, IReadOnlyList<CategoryDto>>
{
    public async Task<Result<IReadOnlyList<CategoryDto>>> Handle(GetCategoriesQuery query, CancellationToken cancellationToken) =>
        Result.Success(await reads.GetCategoriesAsync(query.IncludeDisabled, cancellationToken));
}

internal sealed record GetSubjectsQuery(long? CategoryId, string? Search, bool IncludeDisabled, bool IncludeTutorCount)
    : IQuery<IReadOnlyList<SubjectDto>>;

/// <summary>
/// Danh sách môn học. Số gia sư mỗi môn thuộc dữ liệu của module Profiles → hỏi qua contract
/// IProfilesModuleApi (giao tiếp SOA giữa 2 module, không JOIN chéo schema).
/// </summary>
internal sealed class GetSubjectsHandler(ICatalogReadService reads, IProfilesModuleApi profiles)
    : IQueryHandler<GetSubjectsQuery, IReadOnlyList<SubjectDto>>
{
    public async Task<Result<IReadOnlyList<SubjectDto>>> Handle(GetSubjectsQuery query, CancellationToken cancellationToken)
    {
        var subjects = await reads.GetSubjectsAsync(
            new SubjectFilter(query.CategoryId, query.Search, query.IncludeDisabled), cancellationToken);

        if (!query.IncludeTutorCount || subjects.Count == 0)
            return Result.Success(subjects);

        var counts = await profiles.CountTutorsBySubjectAsync(subjects.Select(s => s.Id).ToList(), cancellationToken);
        IReadOnlyList<SubjectDto> withCounts = subjects
            .Select(s => s with { TutorCount = counts.GetValueOrDefault(s.Id) })
            .ToList();
        return Result.Success(withCounts);
    }
}

internal sealed record GetGradeLevelsQuery : IQuery<IReadOnlyList<GradeLevelDto>>;

internal sealed class GetGradeLevelsHandler(ICatalogReadService reads)
    : IQueryHandler<GetGradeLevelsQuery, IReadOnlyList<GradeLevelDto>>
{
    public async Task<Result<IReadOnlyList<GradeLevelDto>>> Handle(GetGradeLevelsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await reads.GetGradeLevelsAsync(cancellationToken));
}
