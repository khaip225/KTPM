using FluentValidation;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Identity.Contracts;
using TutorMatch.Modules.Profiles.Application.Events;
using TutorMatch.Modules.Profiles.Domain;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Profiles.Application.Me;

// =====================================================================
// GET /me — hồ sơ của người dùng đang đăng nhập
// =====================================================================
internal sealed record GetMyProfileQuery : IQuery<MyProfileDto>;

internal sealed class GetMyProfileHandler(
    ICurrentUser currentUser,
    IProfilesReadService reads,
    IIdentityModuleApi identity,
    ProfileProvisioner provisioner) : IQueryHandler<GetMyProfileQuery, MyProfileDto>
{
    public async Task<Result<MyProfileDto>> Handle(GetMyProfileQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId) return ProfileErrors.ProfileNotFound;

        var profile = await reads.GetProfileAsync(userId, cancellationToken);
        if (profile is not null) return profile;

        // Tự phục hồi: nếu event tạo hồ sơ từng bị lỗi, dựng lại hồ sơ từ dữ liệu của Identity (qua contract).
        var account = await identity.GetAccountAsync(userId, cancellationToken);
        if (account is null) return ProfileErrors.ProfileNotFound;

        await provisioner.EnsureAsync(account.Id, account.Email, account.Phone, account.Email.Split('@')[0],
            account.Role, account.Status, cancellationToken);
        return (await reads.GetProfileAsync(userId, cancellationToken))!;
    }
}

// =====================================================================
// FR-PROFILE-01 — Cập nhật thông tin cá nhân
// =====================================================================
internal sealed record UpdateMyProfileCommand(
    string FullName,
    string? Gender,
    DateOnly? BirthDate,
    string? Address,
    decimal? Latitude,
    decimal? Longitude,
    string? Bio) : ICommand<MyProfileDto>;

internal sealed class UpdateMyProfileValidator : AbstractValidator<UpdateMyProfileCommand>
{
    public UpdateMyProfileValidator()
    {
        RuleFor(c => c.FullName).NotEmpty().WithMessage("Họ tên không được để trống.").MaximumLength(UserProfile.FullNameMaxLength);
        RuleFor(c => c.Gender).IsEnumName(typeof(Gender), caseSensitive: false).When(c => c.Gender is not null)
            .WithMessage("Giới tính: Male, Female hoặc Other.");
        RuleFor(c => c.BirthDate).LessThan(DateOnly.FromDateTime(DateTime.Today)).When(c => c.BirthDate is not null)
            .WithMessage("Ngày sinh không hợp lệ.");
        RuleFor(c => c.Address).MaximumLength(500);
        RuleFor(c => c.Latitude).InclusiveBetween(-90, 90).When(c => c.Latitude is not null);
        RuleFor(c => c.Longitude).InclusiveBetween(-180, 180).When(c => c.Longitude is not null);
        RuleFor(c => c.Bio).MaximumLength(2000);
    }
}

internal sealed class UpdateMyProfileHandler(
    ICurrentUser currentUser,
    IUserProfileRepository users,
    IProfilesUnitOfWork unitOfWork,
    IProfilesReadService reads,
    TutorMatch.Modules.Moderation.Contracts.IModerationModuleApi moderation,
    TutorMatch.Application.Abstractions.Events.IEventBus eventBus)
    : ICommandHandler<UpdateMyProfileCommand, MyProfileDto>
{
    public async Task<Result<MyProfileDto>> Handle(UpdateMyProfileCommand c, CancellationToken cancellationToken)
    {
        var user = currentUser.UserId is { } id ? await users.GetByIdAsync(id, cancellationToken) : null;
        if (user is null) return ProfileErrors.ProfileNotFound;

        // FR-MOD-01 / BR-01: phần giới thiệu không được chứa SĐT, email, link MXH → che đi và báo admin duyệt.
        var bio = c.Bio;
        var screening = moderation.Screen(bio);
        if (screening.IsFlagged) bio = moderation.Mask(bio!, screening.Matches);

        user.UpdatePersonalInfo(
            c.FullName, c.Gender is null ? null : Enum.Parse<Gender>(c.Gender, true), c.BirthDate,
            c.Address, c.Latitude, c.Longitude, bio);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (screening.IsFlagged)
            await eventBus.PublishAsync(new TutorMatch.Modules.Moderation.Contracts.ContentFlaggedIntegrationEvent(
                TutorMatch.Modules.Moderation.Contracts.ModerationTargets.Bio, user.Id, user.Id, c.Bio!, screening.Reasons, screening.Matches),
                cancellationToken);

        return (await reads.GetProfileAsync(user.Id, cancellationToken))!;
    }
}

// ---------- Ảnh đại diện ----------
internal sealed record UploadMyAvatarCommand(FileUpload File) : ICommand<MyProfileDto>;

internal sealed class UploadMyAvatarValidator : AbstractValidator<UploadMyAvatarCommand>
{
    public UploadMyAvatarValidator()
    {
        RuleFor(c => c.File.ContentType).Must(FileRules.ImageContentTypes.Contains)
            .WithName("file").WithMessage("Ảnh đại diện phải là JPG, PNG hoặc WEBP.");
        RuleFor(c => c.File.Length).InclusiveBetween(1, FileRules.MaxImageBytes)
            .WithName("file").WithMessage("Ảnh tối đa 5 MB.");
    }
}

internal sealed class UploadMyAvatarHandler(
    ICurrentUser currentUser,
    IUserProfileRepository users,
    IFileStorage storage,
    IProfilesUnitOfWork unitOfWork,
    IProfilesReadService reads) : ICommandHandler<UploadMyAvatarCommand, MyProfileDto>
{
    public async Task<Result<MyProfileDto>> Handle(UploadMyAvatarCommand command, CancellationToken cancellationToken)
    {
        var user = currentUser.UserId is { } id ? await users.GetByIdAsync(id, cancellationToken) : null;
        if (user is null) return ProfileErrors.ProfileNotFound;

        var stored = await storage.SaveAsync(command.File, "avatars", cancellationToken);
        var oldUrl = user.AvatarUrl;
        user.ChangeAvatar(stored.Url);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (oldUrl is not null) await storage.DeleteAsync(oldUrl, cancellationToken);
        return (await reads.GetProfileAsync(user.Id, cancellationToken))!;
    }
}

// =====================================================================
// FR-PROFILE-02 — Hồ sơ giảng dạy của gia sư
// =====================================================================
internal sealed record UpdateMyTutorProfileCommand(
    int ExperienceYears,
    decimal TeachingFee,
    string? EducationLevel,
    string? University,
    string? Major,
    string TeachingMode,
    IReadOnlyList<long> SubjectIds) : ICommand<MyProfileDto>;

internal sealed class UpdateMyTutorProfileValidator : AbstractValidator<UpdateMyTutorProfileCommand>
{
    public UpdateMyTutorProfileValidator()
    {
        RuleFor(c => c.ExperienceYears).InclusiveBetween(0, 60).WithMessage("Số năm kinh nghiệm từ 0 đến 60.");
        RuleFor(c => c.TeachingFee).InclusiveBetween(0, TutorProfile.MaxTeachingFee).WithMessage("Học phí không hợp lệ.");
        RuleFor(c => c.TeachingMode).IsEnumName(typeof(TeachingMode), caseSensitive: false)
            .WithMessage("Hình thức dạy: Online, Offline hoặc Both.");
        RuleFor(c => c.SubjectIds).NotEmpty().WithMessage("Chọn ít nhất một môn dạy.")
            .Must(ids => ids.Count <= 10).WithMessage("Tối đa 10 môn.");
        RuleFor(c => c.EducationLevel).MaximumLength(255);
        RuleFor(c => c.University).MaximumLength(255);
        RuleFor(c => c.Major).MaximumLength(255);
    }
}

internal sealed class UpdateMyTutorProfileHandler(
    ICurrentUser currentUser,
    ITutorProfileRepository tutors,
    SubjectValidator subjects,
    IDateTimeProvider clock,
    IProfilesUnitOfWork unitOfWork,
    IProfilesReadService reads) : ICommandHandler<UpdateMyTutorProfileCommand, MyProfileDto>
{
    public async Task<Result<MyProfileDto>> Handle(UpdateMyTutorProfileCommand c, CancellationToken cancellationToken)
    {
        var tutor = currentUser.UserId is { } id ? await tutors.GetByUserIdAsync(id, cancellationToken) : null;
        if (tutor is null) return ProfileErrors.NotATutor;

        var check = await subjects.EnsureActiveAsync(c.SubjectIds, cancellationToken);
        if (check.IsFailure) return check.Error;

        tutor.UpdateTeachingProfile(c.ExperienceYears, c.TeachingFee, c.EducationLevel, c.University, c.Major,
            Enum.Parse<TeachingMode>(c.TeachingMode, ignoreCase: true));
        tutor.SetSubjects(c.SubjectIds, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reads.GetProfileAsync(tutor.UserId, cancellationToken))!;
    }
}

// =====================================================================
// FR-PROFILE-03 — Hồ sơ học tập của học viên
// =====================================================================
internal sealed record UpdateMyStudentProfileCommand(
    string? Grade,
    string? ParentName,
    string? ParentPhone,
    string? LearningGoal,
    decimal? BudgetMin,
    decimal? BudgetMax,
    IReadOnlyList<long> SubjectIds) : ICommand<MyProfileDto>;

internal sealed class UpdateMyStudentProfileValidator : AbstractValidator<UpdateMyStudentProfileCommand>
{
    public UpdateMyStudentProfileValidator()
    {
        RuleFor(c => c.Grade).MaximumLength(50);
        RuleFor(c => c.ParentName).MaximumLength(255);
        RuleFor(c => c.ParentPhone).Matches(@"^(0|\+84)(3|5|7|8|9)\d{8}$").When(c => !string.IsNullOrWhiteSpace(c.ParentPhone))
            .WithMessage("Số điện thoại phụ huynh không hợp lệ.");
        RuleFor(c => c.LearningGoal).MaximumLength(2000);
        RuleFor(c => c.BudgetMin).GreaterThanOrEqualTo(0).When(c => c.BudgetMin is not null);
        RuleFor(c => c.BudgetMax).GreaterThanOrEqualTo(c => c.BudgetMin ?? 0).When(c => c.BudgetMax is not null)
            .WithMessage("Ngân sách tối đa phải lớn hơn hoặc bằng tối thiểu.");
        RuleFor(c => c.SubjectIds).Must(ids => ids.Count <= 10).WithMessage("Tối đa 10 môn.");
    }
}

internal sealed class UpdateMyStudentProfileHandler(
    ICurrentUser currentUser,
    IStudentProfileRepository students,
    SubjectValidator subjects,
    IDateTimeProvider clock,
    IProfilesUnitOfWork unitOfWork,
    IProfilesReadService reads) : ICommandHandler<UpdateMyStudentProfileCommand, MyProfileDto>
{
    public async Task<Result<MyProfileDto>> Handle(UpdateMyStudentProfileCommand c, CancellationToken cancellationToken)
    {
        var student = currentUser.UserId is { } id ? await students.GetByUserIdAsync(id, cancellationToken) : null;
        if (student is null) return ProfileErrors.NotAStudent;

        var check = await subjects.EnsureActiveAsync(c.SubjectIds, cancellationToken);
        if (check.IsFailure) return check.Error;

        student.UpdateLearningProfile(c.Grade, c.ParentName, c.ParentPhone, c.LearningGoal, c.BudgetMin, c.BudgetMax);
        student.SetSubjects(c.SubjectIds, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reads.GetProfileAsync(student.UserId, cancellationToken))!;
    }
}

/// <summary>Kiểm tra môn học hợp lệ bằng contract của Catalog (Profiles không đọc DB của Catalog).</summary>
internal sealed class SubjectValidator(ICatalogModuleApi catalog)
{
    public async Task<Result> EnsureActiveAsync(IReadOnlyCollection<long> subjectIds, CancellationToken cancellationToken)
    {
        if (subjectIds.Count == 0) return Result.Success();

        var distinct = subjectIds.Distinct().ToList();
        var found = await catalog.GetSubjectsAsync(distinct, cancellationToken);
        var invalid = distinct.Except(found.Where(s => s.IsActive).Select(s => s.Id)).ToList();
        return invalid.Count == 0 ? Result.Success() : ProfileErrors.InvalidSubjects(invalid);
    }
}
