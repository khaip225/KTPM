using TutorMatch.SharedKernel.Primitives;

namespace TutorMatch.Modules.Profiles.Domain;

internal enum Gender
{
    Male,
    Female,
    Other,
}

/// <summary>
/// Hồ sơ người dùng (bảng users — FR-PROFILE-01).
/// Khoá chính DÙNG CHUNG với accounts.id của module Identity (quan hệ 1–1), nên Id do Identity cấp,
/// không tự tăng. Email/SĐT/trạng thái là bản sao (read model) đồng bộ qua integration event,
/// giúp màn quản trị người dùng truy vấn trong 1 module mà không JOIN chéo schema.
/// </summary>
internal sealed class UserProfile : AggregateRoot, IAuditable, ISoftDeletable
{
    public const int FullNameMaxLength = 255;

    private UserProfile()
    {
    }

    public string Email { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    /// <summary>ADMIN | TUTOR | STUDENT.</summary>
    public string Role { get; private set; } = string.Empty;

    /// <summary>Bản sao trạng thái tài khoản (Pending/Active/Disabled/Banned).</summary>
    public string AccountStatus { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    public Gender? Gender { get; private set; }

    public DateOnly? BirthDate { get; private set; }

    public string? AvatarUrl { get; private set; }

    public string? Address { get; private set; }

    public decimal? Latitude { get; private set; }

    public decimal? Longitude { get; private set; }

    public string? Bio { get; private set; }

    public bool IsOnline { get; private set; }

    /// <summary>Ghi chú nội bộ của quản trị viên về người dùng.</summary>
    public string? AdminNote { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public static UserProfile Create(long accountId, string email, string phone, string fullName, string role, string accountStatus) =>
        new()
        {
            Id = accountId,
            Email = email,
            Phone = phone,
            FullName = fullName.Trim(),
            Role = role,
            AccountStatus = accountStatus,
        };

    public void UpdatePersonalInfo(
        string fullName, Gender? gender, DateOnly? birthDate, string? address, decimal? latitude, decimal? longitude, string? bio)
    {
        FullName = fullName.Trim();
        Gender = gender;
        BirthDate = birthDate;
        Address = Clean(address);
        Latitude = latitude;
        Longitude = longitude;
        Bio = Clean(bio);
    }

    public void ChangeAvatar(string avatarUrl) => AvatarUrl = avatarUrl;

    public void SyncAccountStatus(string accountStatus) => AccountStatus = accountStatus;

    public void SetAdminNote(string? note) => AdminNote = Clean(note);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
