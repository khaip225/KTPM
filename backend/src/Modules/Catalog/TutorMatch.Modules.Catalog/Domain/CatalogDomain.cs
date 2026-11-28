using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Catalog.Domain;

/// <summary>Trạng thái danh mục / môn học (ENUM('ACTIVE','DISABLED') trong SRS).</summary>
internal enum CatalogStatus
{
    Active,
    Disabled,
}

/// <summary>Danh mục môn học — FR-SUBJECT-01 (vd. "Khoa học Tự nhiên").</summary>
internal sealed class SubjectCategory : AggregateRoot, IAuditable, ISoftDeletable
{
    public const int NameMaxLength = 100;
    public const int IconMaxLength = 50;

    private SubjectCategory()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    /// <summary>Tên icon lucide-react FE hiển thị (Atom, BookOpen, Languages...).</summary>
    public string IconName { get; private set; } = "BookOpen";

    public CatalogStatus Status { get; private set; } = CatalogStatus.Active;

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public static SubjectCategory Create(string name, string? description, string? iconName) => new()
    {
        Name = name.Trim(),
        Description = Normalize(description),
        IconName = string.IsNullOrWhiteSpace(iconName) ? "BookOpen" : iconName.Trim(),
    };

    public void Update(string name, string? description, string? iconName)
    {
        Name = name.Trim();
        Description = Normalize(description);
        if (!string.IsNullOrWhiteSpace(iconName)) IconName = iconName.Trim();
    }

    public void ChangeStatus(CatalogStatus status) => Status = status;

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Môn học — thuộc 1 danh mục; một gia sư dạy nhiều môn (FR-SUBJECT-02).</summary>
internal sealed class Subject : AggregateRoot, IAuditable, ISoftDeletable
{
    public const int NameMaxLength = 100;
    public const int CodeMaxLength = 20;

    private Subject()
    {
    }

    public long CategoryId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Mã môn viết tắt (vd. PHY101) — luôn in hoa, duy nhất.</summary>
    public string Code { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public CatalogStatus Status { get; private set; } = CatalogStatus.Active;

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public static Subject Create(long categoryId, string name, string code, string? description) => new()
    {
        CategoryId = categoryId,
        Name = name.Trim(),
        Code = NormalizeCode(code),
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
    };

    public void Update(long categoryId, string name, string code, string? description)
    {
        CategoryId = categoryId;
        Name = name.Trim();
        Code = NormalizeCode(code);
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void ChangeStatus(CatalogStatus status) => Status = status;

    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();
}

/// <summary>Cấp học (Tiểu học, THCS, THPT...) — FR-SUBJECT-01 "Cấp học".</summary>
internal sealed class GradeLevel : AggregateRoot
{
    private GradeLevel()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public int SortOrder { get; private set; }

    public static GradeLevel Create(string name, int sortOrder) => new() { Name = name, SortOrder = sortOrder };
}

internal static class CatalogErrors
{
    public static Error CategoryNotFound(long id) =>
        Error.NotFound("Catalog.CategoryNotFound", $"Không tìm thấy danh mục #{id}.");

    public static Error CategoryNameTaken(string name) =>
        Error.Conflict("Catalog.CategoryNameTaken", $"Danh mục \"{name}\" đã tồn tại.");

    public static Error CategoryHasSubjects =>
        Error.Conflict("Catalog.CategoryHasSubjects", "Danh mục còn môn học, hãy chuyển hoặc xoá các môn học trước.");

    public static Error SubjectNotFound(long id) =>
        Error.NotFound("Catalog.SubjectNotFound", $"Không tìm thấy môn học #{id}.");

    public static Error SubjectNameTaken(string name) =>
        Error.Conflict("Catalog.SubjectNameTaken", $"Môn học \"{name}\" đã tồn tại.");

    public static Error SubjectCodeTaken(string code) =>
        Error.Conflict("Catalog.SubjectCodeTaken", $"Mã môn \"{code}\" đã được sử dụng.");
}
