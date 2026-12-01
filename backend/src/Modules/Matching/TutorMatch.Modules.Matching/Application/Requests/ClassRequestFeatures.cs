using FluentValidation;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Modules.Matching.Contracts;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Matching.Domain;
using TutorMatch.Modules.Moderation.Contracts;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Matching.Application.Requests;

// =====================================================================
// Học viên đặt lịch / học thử trực tiếp với gia sư
// =====================================================================
internal sealed record CreateClassRequestCommand(
    long TutorUserId,
    long SubjectId,
    string? Message,
    string? ProposedSchedule,
    string TeachingMode,
    string? Address,
    decimal? ProposedFee,
    bool IsTrial) : ICommand<ClassRequestDto>;

internal sealed class CreateClassRequestValidator : AbstractValidator<CreateClassRequestCommand>
{
    public CreateClassRequestValidator()
    {
        RuleFor(c => c.TutorUserId).GreaterThan(0);
        RuleFor(c => c.SubjectId).GreaterThan(0).WithMessage("Chọn môn học.");
        RuleFor(c => c.TeachingMode).IsEnumName(typeof(TeachingMode), caseSensitive: false)
            .WithMessage("Hình thức: Online, Offline hoặc Both.");
        RuleFor(c => c.Message).MaximumLength(1000);
        RuleFor(c => c.ProposedSchedule).MaximumLength(500);
        RuleFor(c => c.ProposedFee).InclusiveBetween(10_000, 10_000_000).When(c => c.ProposedFee is not null);
    }
}

internal sealed class CreateClassRequestHandler(
    ICurrentUser currentUser,
    IProfilesModuleApi profiles,
    IModerationModuleApi moderation,
    IClassRequestRepository requests,
    IMatchingUnitOfWork unitOfWork,
    IMatchingReadService reads,
    IEventBus eventBus) : ICommandHandler<CreateClassRequestCommand, ClassRequestDto>
{
    public async Task<Result<ClassRequestDto>> Handle(CreateClassRequestCommand c, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId!.Value;
        var tutor = await profiles.GetTutorAsync(c.TutorUserId, cancellationToken);
        if (tutor is null) return MatchingErrors.TutorNotFound;
        if (!tutor.SubjectIds.Contains(c.SubjectId)) return MatchingErrors.SubjectNotTaught;
        if (await requests.HasPendingAsync(studentId, c.TutorUserId, cancellationToken)) return MatchingErrors.RequestDuplicate;

        var message = moderation.Screen(c.Message).IsFlagged ? "[Nội dung liên hệ đã bị ẩn theo quy định]" : c.Message;

        var created = ClassRequest.Create(
            studentId, c.TutorUserId, c.SubjectId, message, c.ProposedSchedule,
            Enum.Parse<TeachingMode>(c.TeachingMode, true), c.Address, c.ProposedFee ?? tutor.TeachingFee, c.IsTrial);
        if (created.IsFailure) return created.Error;

        requests.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await eventBus.PublishAsync(
            new ClassRequestCreatedIntegrationEvent(created.Value.Id, studentId, c.TutorUserId, c.IsTrial), cancellationToken);
        return (await reads.GetClassRequestAsync(created.Value.Id, cancellationToken))!;
    }
}

internal sealed record GetMyClassRequestsQuery(bool AsTutor) : IQuery<IReadOnlyList<ClassRequestDto>>;

internal sealed class GetMyClassRequestsHandler(ICurrentUser currentUser, IMatchingReadService reads)
    : IQueryHandler<GetMyClassRequestsQuery, IReadOnlyList<ClassRequestDto>>
{
    public async Task<Result<IReadOnlyList<ClassRequestDto>>> Handle(GetMyClassRequestsQuery q, CancellationToken cancellationToken) =>
        Result.Success(await reads.GetClassRequestsAsync(currentUser.UserId!.Value, q.AsTutor, cancellationToken));
}

// =====================================================================
// FR-MATCH-03 — Gia sư phản hồi yêu cầu: Accept (cần KYC) / Reject
// =====================================================================
internal sealed record RespondClassRequestCommand(long RequestId, bool Accept, string? Reason) : ICommand<ClassRequestDto>;

internal sealed class RespondClassRequestHandler(
    ICurrentUser currentUser,
    IProfilesModuleApi profiles,
    IClassRequestRepository requests,
    IDateTimeProvider clock,
    IMatchingUnitOfWork unitOfWork,
    IMatchingReadService reads,
    IEventBus eventBus) : ICommandHandler<RespondClassRequestCommand, ClassRequestDto>
{
    public async Task<Result<ClassRequestDto>> Handle(RespondClassRequestCommand c, CancellationToken cancellationToken)
    {
        var tutorId = currentUser.UserId!.Value;
        var request = await requests.GetByIdAsync(c.RequestId, cancellationToken);
        if (request is null) return MatchingErrors.RequestNotFound;

        if (c.Accept && !await profiles.IsTutorKycVerifiedAsync(tutorId, cancellationToken))
            return MatchingErrors.KycRequired;

        var result = c.Accept ? request.Accept(tutorId, clock.UtcNow) : request.Reject(tutorId, c.Reason, clock.UtcNow);
        if (result.IsFailure) return result.Error;

        // Accept → ClassRequestAcceptedDomainEvent → MatchConfirmed → Classroom tạo lớp.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await eventBus.PublishAsync(new ClassRequestRespondedIntegrationEvent(
            request.Id, request.StudentUserId, request.TutorUserId, c.Accept, request.RejectReason), cancellationToken);
        return (await reads.GetClassRequestAsync(request.Id, cancellationToken))!;
    }
}

internal sealed record CancelClassRequestCommand(long RequestId) : ICommand;

internal sealed class CancelClassRequestHandler(
    ICurrentUser currentUser, IClassRequestRepository requests, IDateTimeProvider clock, IMatchingUnitOfWork unitOfWork)
    : ICommandHandler<CancelClassRequestCommand>
{
    public async Task<Result> Handle(CancelClassRequestCommand c, CancellationToken cancellationToken)
    {
        var request = await requests.GetByIdAsync(c.RequestId, cancellationToken);
        if (request is null) return MatchingErrors.RequestNotFound;

        var result = request.Cancel(currentUser.UserId!.Value, clock.UtcNow);
        if (result.IsSuccess) await unitOfWork.SaveChangesAsync(cancellationToken);
        return result;
    }
}
