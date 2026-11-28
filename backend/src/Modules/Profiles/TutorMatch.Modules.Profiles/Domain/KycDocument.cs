using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Profiles.Domain;

internal enum KycDocumentType
{
    IdCard,
    StudentCard,
    Degree,
    Certificate,
}

internal enum KycDocumentStatus
{
    Pending,
    Approved,
    Rejected,
}

/// <summary>Tài liệu xác thực danh tính của gia sư (bảng kyc_documents — FR-KYC-01).</summary>
internal sealed class KycDocument : AggregateRoot, IAuditable
{
    private KycDocument()
    {
    }

    public long UserId { get; private set; }

    public KycDocumentType DocumentType { get; private set; }

    public string FileUrl { get; private set; } = string.Empty;

    public string FileName { get; private set; } = string.Empty;

    public KycDocumentStatus Status { get; private set; } = KycDocumentStatus.Pending;

    /// <summary>Lý do từ chối (nếu có).</summary>
    public string? AdminNote { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public static KycDocument Upload(long userId, KycDocumentType type, string fileUrl, string fileName) => new()
    {
        UserId = userId,
        DocumentType = type,
        FileUrl = fileUrl,
        FileName = fileName,
    };

    public void Approve()
    {
        Status = KycDocumentStatus.Approved;
        AdminNote = null;
    }

    public void Reject(string reason)
    {
        Status = KycDocumentStatus.Rejected;
        AdminNote = reason;
    }
}

internal static class ProfileErrors
{
    public static readonly Error ProfileNotFound = Error.NotFound("Profile.NotFound", "Không tìm thấy hồ sơ người dùng.");

    public static readonly Error NotATutor = Error.Forbidden("Profile.NotATutor", "Chức năng chỉ dành cho gia sư.");

    public static readonly Error NotAStudent = Error.Forbidden("Profile.NotAStudent", "Chức năng chỉ dành cho học viên.");

    public static readonly Error KycAlreadyApproved =
        Error.Conflict("Kyc.AlreadyApproved", "Hồ sơ KYC đã được duyệt, không cần nộp thêm.");

    public static readonly Error KycNotPending =
        Error.Conflict("Kyc.NotPending", "Hồ sơ KYC không ở trạng thái chờ duyệt.");

    public static readonly Error KycDocumentNotFound =
        Error.NotFound("Kyc.DocumentNotFound", "Không tìm thấy tài liệu KYC.");

    public static readonly Error KycDocumentLocked =
        Error.Conflict("Kyc.DocumentLocked", "Chỉ xoá được tài liệu đang chờ duyệt.");

    public static Error InvalidSubjects(IEnumerable<long> ids) =>
        Error.Validation("Profile.InvalidSubjects", $"Môn học không tồn tại hoặc đã ngừng: {string.Join(", ", ids)}.");

    public static readonly Error InvalidFile =
        Error.Validation("File.Invalid", "File không hợp lệ (chỉ nhận JPG, PNG, WEBP hoặc PDF, dung lượng cho phép).");
}
