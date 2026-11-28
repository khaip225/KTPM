namespace TutorMatch.Application.Abstractions.Services;

/// <summary>Thời gian hệ thống — trừu tượng hóa để unit test giả lập được (post hết hạn 14 ngày, nhắc lịch...).</summary>
public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}

/// <summary>Người dùng đang gọi API (đọc từ JWT claims).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    long? UserId { get; }

    string? Role { get; }

    bool IsInRole(string role);
}

/// <summary>Vai trò người dùng (FR-AUTH-04).</summary>
public static class Roles
{
    public const string Admin = "ADMIN";
    public const string Tutor = "TUTOR";
    public const string Student = "STUDENT";
}
