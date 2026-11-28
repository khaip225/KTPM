using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Catalog.Application;
using TutorMatch.Modules.Catalog.Application.Categories;
using TutorMatch.Modules.Catalog.Application.Subjects;

namespace TutorMatch.Modules.Catalog.Api;

/// <summary>Danh mục, môn học, cấp học — công khai (FE cần cho form đăng ký/tìm kiếm).</summary>
[Route("api/v1/catalog")]
[Tags("Catalog")]
[AllowAnonymous]
internal sealed class CatalogController : ApiControllerBase
{
    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories(CancellationToken ct) =>
        FromResult(await Sender.Send(new GetCategoriesQuery(IncludeDisabled: false), ct));

    [HttpGet("subjects")]
    public async Task<IActionResult> GetSubjects([FromQuery] long? categoryId, [FromQuery] string? search, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetSubjectsQuery(categoryId, search, IncludeDisabled: false, IncludeTutorCount: false), ct));

    [HttpGet("grade-levels")]
    public async Task<IActionResult> GetGradeLevels(CancellationToken ct) =>
        FromResult(await Sender.Send(new GetGradeLevelsQuery(), ct));
}

/// <summary>Quản trị danh mục & môn học (FR-SUBJECT-01) — chỉ Admin.</summary>
[Route("api/v1/admin/catalog")]
[Tags("Admin · Catalog")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminCatalogController : ApiControllerBase
{
    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories(CancellationToken ct) =>
        FromResult(await Sender.Send(new GetCategoriesQuery(IncludeDisabled: true), ct));

    [HttpPost("categories")]
    public async Task<IActionResult> CreateCategory(CategoryRequest request, CancellationToken ct) =>
        FromResult(await Sender.Send(new CreateCategoryCommand(request.Name, request.Description, request.IconName), ct));

    [HttpPut("categories/{id:long}")]
    public async Task<IActionResult> UpdateCategory(long id, CategoryRequest request, CancellationToken ct) =>
        FromResult(await Sender.Send(
            new UpdateCategoryCommand(id, request.Name, request.Description, request.IconName, request.Status), ct));

    [HttpDelete("categories/{id:long}")]
    public async Task<IActionResult> DeleteCategory(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new DeleteCategoryCommand(id), ct));

    [HttpGet("subjects")]
    public async Task<IActionResult> GetSubjects([FromQuery] long? categoryId, [FromQuery] string? search, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetSubjectsQuery(categoryId, search, IncludeDisabled: true, IncludeTutorCount: true), ct));

    [HttpPost("subjects")]
    public async Task<IActionResult> CreateSubject(SubjectRequest request, CancellationToken ct) =>
        FromResult(await Sender.Send(
            new CreateSubjectCommand(request.CategoryId, request.Name, request.Code, request.Description), ct));

    [HttpPut("subjects/{id:long}")]
    public async Task<IActionResult> UpdateSubject(long id, SubjectRequest request, CancellationToken ct) =>
        FromResult(await Sender.Send(
            new UpdateSubjectCommand(id, request.CategoryId, request.Name, request.Code, request.Description, request.Status), ct));

    [HttpDelete("subjects/{id:long}")]
    public async Task<IActionResult> DeleteSubject(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new DeleteSubjectCommand(id), ct));
}

internal sealed record CategoryRequest(string Name, string? Description, string? IconName, string? Status);

internal sealed record SubjectRequest(long CategoryId, string Name, string Code, string? Description, string? Status);
