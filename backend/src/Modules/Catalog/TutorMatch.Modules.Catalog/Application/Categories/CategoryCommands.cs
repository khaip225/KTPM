using FluentValidation;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Modules.Catalog.Domain;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Catalog.Application.Categories;

// ---------- Tạo danh mục ----------
internal sealed record CreateCategoryCommand(string Name, string? Description, string? IconName) : ICommand<CategoryDto>;

internal sealed class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryValidator()
    {
        RuleFor(c => c.Name).NotEmpty().WithMessage("Tên danh mục không được để trống.")
            .MaximumLength(SubjectCategory.NameMaxLength);
        RuleFor(c => c.IconName).MaximumLength(SubjectCategory.IconMaxLength);
    }
}

internal sealed class CreateCategoryHandler(
    ISubjectCategoryRepository categories, ICatalogUnitOfWork unitOfWork, ICatalogReadService reads)
    : ICommandHandler<CreateCategoryCommand, CategoryDto>
{
    public async Task<Result<CategoryDto>> Handle(CreateCategoryCommand command, CancellationToken cancellationToken)
    {
        if (await categories.NameExistsAsync(command.Name.Trim(), null, cancellationToken))
            return CatalogErrors.CategoryNameTaken(command.Name);

        var category = SubjectCategory.Create(command.Name, command.Description, command.IconName);
        categories.Add(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return (await reads.GetCategoryAsync(category.Id, cancellationToken))!;
    }
}

// ---------- Cập nhật danh mục ----------
internal sealed record UpdateCategoryCommand(long Id, string Name, string? Description, string? IconName, string? Status)
    : ICommand<CategoryDto>;

internal sealed class UpdateCategoryValidator : AbstractValidator<UpdateCategoryCommand>
{
    public UpdateCategoryValidator()
    {
        RuleFor(c => c.Name).NotEmpty().WithMessage("Tên danh mục không được để trống.")
            .MaximumLength(SubjectCategory.NameMaxLength);
        RuleFor(c => c.Status).IsEnumName(typeof(CatalogStatus), caseSensitive: false)
            .When(c => c.Status is not null).WithMessage("Trạng thái chỉ nhận Active hoặc Disabled.");
    }
}

internal sealed class UpdateCategoryHandler(
    ISubjectCategoryRepository categories, ICatalogUnitOfWork unitOfWork, ICatalogReadService reads)
    : ICommandHandler<UpdateCategoryCommand, CategoryDto>
{
    public async Task<Result<CategoryDto>> Handle(UpdateCategoryCommand command, CancellationToken cancellationToken)
    {
        var category = await categories.GetByIdAsync(command.Id, cancellationToken);
        if (category is null) return CatalogErrors.CategoryNotFound(command.Id);

        if (await categories.NameExistsAsync(command.Name.Trim(), command.Id, cancellationToken))
            return CatalogErrors.CategoryNameTaken(command.Name);

        category.Update(command.Name, command.Description, command.IconName);
        if (command.Status is not null)
            category.ChangeStatus(Enum.Parse<CatalogStatus>(command.Status, ignoreCase: true));

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reads.GetCategoryAsync(category.Id, cancellationToken))!;
    }
}

// ---------- Xoá danh mục (soft delete, chỉ khi không còn môn học) ----------
internal sealed record DeleteCategoryCommand(long Id) : ICommand;

internal sealed class DeleteCategoryHandler(
    ISubjectCategoryRepository categories, ISubjectRepository subjects, ICatalogUnitOfWork unitOfWork)
    : ICommandHandler<DeleteCategoryCommand>
{
    public async Task<Result> Handle(DeleteCategoryCommand command, CancellationToken cancellationToken)
    {
        var category = await categories.GetByIdAsync(command.Id, cancellationToken);
        if (category is null) return CatalogErrors.CategoryNotFound(command.Id);

        if (await subjects.AnyInCategoryAsync(command.Id, cancellationToken))
            return CatalogErrors.CategoryHasSubjects;

        categories.Remove(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
