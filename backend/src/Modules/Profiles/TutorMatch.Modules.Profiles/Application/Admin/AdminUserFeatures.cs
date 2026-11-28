using FluentValidation;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Modules.Identity.Contracts;
using TutorMatch.Modules.Profiles.Domain;
using TutorMatch.SharedKernel.Paging;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Profiles.Application.Admin;

internal sealed record GetUsersQuery(string? Role, string? Status, string? Search, int Page, int PageSize)
    : IQuery<PagedResult<AdminUserListItemDto>>;

internal sealed class GetUsersHandler(IProfilesReadService reads) : IQueryHandler<GetUsersQuery, PagedResult<AdminUserListItemDto>>
{
    public async Task<Result<PagedResult<AdminUserListItemDto>>> Handle(GetUsersQuery q, CancellationToken cancellationToken) =>
        Result.Success(await reads.GetUsersAsync(new UserFilter(q.Role, q.Status, q.Search), new PageRequest(q.Page, q.PageSize), cancellationToken));
}

/// <summary>Chi tiết người dùng cho admin: dữ liệu hồ sơ (Profiles) + thông tin đăng nhập (Identity, qua contract).</summary>
internal sealed record GetUserDetailQuery(long UserId) : IQuery<MyProfileDto>;

internal sealed class GetUserDetailHandler(IProfilesReadService reads, IIdentityModuleApi identity, IUserProfileRepository users)
    : IQueryHandler<GetUserDetailQuery, MyProfileDto>
{
    public async Task<Result<MyProfileDto>> Handle(GetUserDetailQuery query, CancellationToken cancellationToken)
    {
        var profile = await reads.GetProfileAsync(query.UserId, cancellationToken);
        if (profile is null) return ProfileErrors.ProfileNotFound;

        var user = await users.GetByIdAsync(query.UserId, cancellationToken);
        var account = await identity.GetAccountAsync(query.UserId, cancellationToken);

        return profile with
        {
            AdminNote = user?.AdminNote,
            LastLoginAt = account?.LastLoginAt,
            EmailVerified = account?.EmailVerified,
        };
    }
}

internal sealed record UpdateAdminNoteCommand(long UserId, string? Note) : ICommand;

internal sealed class UpdateAdminNoteValidator : AbstractValidator<UpdateAdminNoteCommand>
{
    public UpdateAdminNoteValidator() => RuleFor(c => c.Note).MaximumLength(2000);
}

internal sealed class UpdateAdminNoteHandler(IUserProfileRepository users, IProfilesUnitOfWork unitOfWork)
    : ICommandHandler<UpdateAdminNoteCommand>
{
    public async Task<Result> Handle(UpdateAdminNoteCommand command, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(command.UserId, cancellationToken);
        if (user is null) return ProfileErrors.ProfileNotFound;

        user.SetAdminNote(command.Note);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
