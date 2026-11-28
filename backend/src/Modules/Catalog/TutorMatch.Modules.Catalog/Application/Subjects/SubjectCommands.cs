using FluentValidation;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Modules.Catalog.Domain;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Catalog.Application.Subjects;

// ---------- Tạo môn học ----------
/// <summary>Các trường chung của lệnh tạo/sửa môn — để dùng chung một bộ validate.</summary>
internal interface ISubjectFields
{
    long CategoryId { get; }

    string Name { get; }

    string Code { get; }
}

internal abstract class SubjectFieldsValidator<T> : AbstractValidator<T>
    where T : ISubjectFields
{
    protected SubjectFieldsValidator()
    {
        RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("Phải chọn danh mục.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên môn học không được để trống.")
            .MaximumLength(Subject.NameMaxLength);
        RuleFor(x => x.Code).NotEmpty().WithMessage("Mã môn không được để trống.")
            .MaximumLength(Subject.CodeMaxLength)
            .Matches("^[A-Za-z0-9_-]+$").WithMessage("Mã môn chỉ gồm chữ, số, '-' hoặc '_'.");
    }
}

internal sealed record CreateSubjectCommand(long CategoryId, string Name, string Code, string? Description)
    : ICommand<SubjectDto>, ISubjectFields;

internal sealed class CreateSubjectValidator : SubjectFieldsValidator<CreateSubjectCommand>;

internal sealed class CreateSubjectHandler(
    ISubjectRepository subjects,
    ISubjectCategoryRepository categories,
    ICatalogUnitOfWork unitOfWork,
    ICatalogReadService reads) : ICommandHandler<CreateSubjectCommand, SubjectDto>
{
    public async Task<Result<SubjectDto>> Handle(CreateSubjectCommand command, CancellationToken cancellationToken)
    {
        var check = await SubjectRules.CheckAsync(
            subjects, categories, command.CategoryId, command.Name, command.Code, excludeId: null, cancellationToken);
        if (check.IsFailure) return check.Error;

        var subject = Subject.Create(command.CategoryId, command.Name, command.Code, command.Description);
        subjects.Add(subject);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return (await reads.GetSubjectAsync(subject.Id, cancellationToken))!;
    }
}

// ---------- Cập nhật môn học ----------
internal sealed record UpdateSubjectCommand(long Id, long CategoryId, string Name, string Code, string? Description, string? Status)
    : ICommand<SubjectDto>, ISubjectFields;

internal sealed class UpdateSubjectValidator : SubjectFieldsValidator<UpdateSubjectCommand>
{
    public UpdateSubjectValidator()
    {
        RuleFor(c => c.Status).IsEnumName(typeof(CatalogStatus), caseSensitive: false)
            .When(c => c.Status is not null).WithMessage("Trạng thái chỉ nhận Active hoặc Disabled.");
    }
}

internal sealed class UpdateSubjectHandler(
    ISubjectRepository subjects,
    ISubjectCategoryRepository categories,
    ICatalogUnitOfWork unitOfWork,
    ICatalogReadService reads) : ICommandHandler<UpdateSubjectCommand, SubjectDto>
{
    public async Task<Result<SubjectDto>> Handle(UpdateSubjectCommand command, CancellationToken cancellationToken)
    {
        var subject = await subjects.GetByIdAsync(command.Id, cancellationToken);
        if (subject is null) return CatalogErrors.SubjectNotFound(command.Id);

        var check = await SubjectRules.CheckAsync(
            subjects, categories, command.CategoryId, command.Name, command.Code, command.Id, cancellationToken);
        if (check.IsFailure) return check.Error;

        subject.Update(command.CategoryId, command.Name, command.Code, command.Description);
        if (command.Status is not null)
            subject.ChangeStatus(Enum.Parse<CatalogStatus>(command.Status, ignoreCase: true));

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reads.GetSubjectAsync(subject.Id, cancellationToken))!;
    }
}

// ---------- Xoá môn học (soft delete) ----------
internal sealed record DeleteSubjectCommand(long Id) : ICommand;

internal sealed class DeleteSubjectHandler(ISubjectRepository subjects, ICatalogUnitOfWork unitOfWork)
    : ICommandHandler<DeleteSubjectCommand>
{
    public async Task<Result> Handle(DeleteSubjectCommand command, CancellationToken cancellationToken)
    {
        var subject = await subjects.GetByIdAsync(command.Id, cancellationToken);
        if (subject is null) return CatalogErrors.SubjectNotFound(command.Id);

        subjects.Remove(subject);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>Quy tắc nghiệp vụ dùng chung khi tạo/sửa môn: danh mục tồn tại, tên và mã không trùng.</summary>
internal static class SubjectRules
{
    public static async Task<Result> CheckAsync(
        ISubjectRepository subjects,
        ISubjectCategoryRepository categories,
        long categoryId,
        string name,
        string code,
        long? excludeId,
        CancellationToken cancellationToken)
    {
        if (await categories.GetByIdAsync(categoryId, cancellationToken) is null)
            return CatalogErrors.CategoryNotFound(categoryId);

        if (await subjects.NameExistsAsync(name.Trim(), excludeId, cancellationToken))
            return CatalogErrors.SubjectNameTaken(name);

        var normalizedCode = Subject.NormalizeCode(code);
        if (await subjects.CodeExistsAsync(normalizedCode, excludeId, cancellationToken))
            return CatalogErrors.SubjectCodeTaken(normalizedCode);

        return Result.Success();
    }
}
