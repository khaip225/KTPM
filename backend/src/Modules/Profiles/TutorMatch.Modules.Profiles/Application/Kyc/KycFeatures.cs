using FluentValidation;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Profiles.Domain;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Profiles.Application.Kyc;

// =====================================================================
// FR-KYC-01 — Gia sư tải lên tài liệu xác thực
// =====================================================================
internal sealed record UploadKycDocumentCommand(string DocumentType, FileUpload File) : ICommand<KycDocumentDto>;

internal sealed class UploadKycDocumentValidator : AbstractValidator<UploadKycDocumentCommand>
{
    public UploadKycDocumentValidator()
    {
        RuleFor(c => c.DocumentType).IsEnumName(typeof(KycDocumentType), caseSensitive: false)
            .WithMessage("Loại giấy tờ: IdCard, StudentCard, Degree hoặc Certificate.");
        RuleFor(c => c.File.ContentType).Must(FileRules.DocumentContentTypes.Contains)
            .WithName("file").WithMessage("Chỉ nhận ảnh JPG/PNG/WEBP hoặc PDF.");
        RuleFor(c => c.File.Length).InclusiveBetween(1, FileRules.MaxDocumentBytes)
            .WithName("file").WithMessage("File tối đa 10 MB.");
    }
}

internal sealed class UploadKycDocumentHandler(
    ICurrentUser currentUser,
    ITutorProfileRepository tutors,
    IKycDocumentRepository documents,
    IFileStorage storage,
    IDateTimeProvider clock,
    IProfilesUnitOfWork unitOfWork) : ICommandHandler<UploadKycDocumentCommand, KycDocumentDto>
{
    public async Task<Result<KycDocumentDto>> Handle(UploadKycDocumentCommand command, CancellationToken cancellationToken)
    {
        var tutor = currentUser.UserId is { } id ? await tutors.GetByUserIdAsync(id, cancellationToken) : null;
        if (tutor is null) return ProfileErrors.NotATutor;

        var submitted = tutor.MarkKycSubmitted(clock.UtcNow);
        if (submitted.IsFailure) return submitted.Error;

        var type = Enum.Parse<KycDocumentType>(command.DocumentType, ignoreCase: true);

        // Mỗi loại giấy tờ chỉ giữ 1 bản đang chờ duyệt: nộp lại thì thay bản cũ.
        foreach (var old in (await documents.GetForTutorAsync(tutor.UserId, KycDocumentStatus.Pending, cancellationToken))
                     .Where(d => d.DocumentType == type))
        {
            documents.Remove(old);
            await storage.DeleteAsync(old.FileUrl, cancellationToken);
        }

        var stored = await storage.SaveAsync(command.File, "kyc", cancellationToken);
        var document = KycDocument.Upload(tutor.UserId, type, stored.Url, stored.FileName);
        documents.Add(document);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return KycMapping.ToDto(document);
    }
}

internal sealed record DeleteKycDocumentCommand(long DocumentId) : ICommand;

internal sealed class DeleteKycDocumentHandler(
    ICurrentUser currentUser, IKycDocumentRepository documents, IFileStorage storage, IProfilesUnitOfWork unitOfWork)
    : ICommandHandler<DeleteKycDocumentCommand>
{
    public async Task<Result> Handle(DeleteKycDocumentCommand command, CancellationToken cancellationToken)
    {
        var document = await documents.GetByIdAsync(command.DocumentId, cancellationToken);
        if (document is null || document.UserId != currentUser.UserId) return ProfileErrors.KycDocumentNotFound;
        if (document.Status != KycDocumentStatus.Pending) return ProfileErrors.KycDocumentLocked;

        documents.Remove(document);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await storage.DeleteAsync(document.FileUrl, cancellationToken);
        return Result.Success();
    }
}

// =====================================================================
// FR-KYC-02 — Admin duyệt / từ chối hồ sơ KYC (cập nhật hồ sơ + tài liệu trong CÙNG 1 transaction)
// =====================================================================
internal sealed record GetKycRequestsQuery(string? Status) : IQuery<IReadOnlyList<KycRequestDto>>;

internal sealed class GetKycRequestsHandler(IProfilesReadService reads)
    : IQueryHandler<GetKycRequestsQuery, IReadOnlyList<KycRequestDto>>
{
    public async Task<Result<IReadOnlyList<KycRequestDto>>> Handle(GetKycRequestsQuery query, CancellationToken cancellationToken)
    {
        KycStatus? status = Enum.TryParse<KycStatus>(query.Status, true, out var parsed) ? parsed : null;
        return Result.Success(await reads.GetKycRequestsAsync(status, cancellationToken));
    }
}

internal sealed record ApproveKycCommand(long TutorUserId) : ICommand;

internal sealed class ApproveKycHandler(
    ITutorProfileRepository tutors, IKycDocumentRepository documents, IDateTimeProvider clock, IProfilesUnitOfWork unitOfWork)
    : ICommandHandler<ApproveKycCommand>
{
    public async Task<Result> Handle(ApproveKycCommand command, CancellationToken cancellationToken)
    {
        var tutor = await tutors.GetByUserIdAsync(command.TutorUserId, cancellationToken);
        if (tutor is null) return ProfileErrors.ProfileNotFound;

        var approved = tutor.ApproveKyc(clock.UtcNow);
        if (approved.IsFailure) return approved;

        foreach (var document in await documents.GetForTutorAsync(tutor.UserId, KycDocumentStatus.Pending, cancellationToken))
            document.Approve();

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal sealed record RejectKycCommand(long TutorUserId, string Reason) : ICommand;

internal sealed class RejectKycValidator : AbstractValidator<RejectKycCommand>
{
    public RejectKycValidator() =>
        RuleFor(c => c.Reason).NotEmpty().WithMessage("Phải nhập lý do từ chối.").MaximumLength(1000);
}

internal sealed class RejectKycHandler(
    ITutorProfileRepository tutors, IKycDocumentRepository documents, IDateTimeProvider clock, IProfilesUnitOfWork unitOfWork)
    : ICommandHandler<RejectKycCommand>
{
    public async Task<Result> Handle(RejectKycCommand command, CancellationToken cancellationToken)
    {
        var tutor = await tutors.GetByUserIdAsync(command.TutorUserId, cancellationToken);
        if (tutor is null) return ProfileErrors.ProfileNotFound;

        var rejected = tutor.RejectKyc(command.Reason, clock.UtcNow);
        if (rejected.IsFailure) return rejected;

        foreach (var document in await documents.GetForTutorAsync(tutor.UserId, KycDocumentStatus.Pending, cancellationToken))
            document.Reject(command.Reason.Trim());

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal static class KycMapping
{
    public static KycDocumentDto ToDto(KycDocument d) =>
        new(d.Id, d.DocumentType.ToString(), d.FileUrl, d.FileName, d.Status.ToString(), d.AdminNote, d.CreatedAt);
}
