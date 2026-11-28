namespace TutorMatch.Application.Abstractions.Services;

/// <summary>
/// Port lưu trữ file (ảnh đại diện, tài liệu KYC, file chat...).
/// Adapter pattern: LocalFileStorage (dev) hoặc CloudinaryFileStorage (SRS mục 6) — đổi bằng cấu hình,
/// tầng nghiệp vụ không thay đổi.
/// </summary>
public interface IFileStorage
{
    Task<StoredFile> SaveAsync(FileUpload file, string folder, CancellationToken cancellationToken = default);

    Task DeleteAsync(string url, CancellationToken cancellationToken = default);
}

/// <summary>File do người dùng tải lên (đã tách khỏi IFormFile để tầng Application không phụ thuộc ASP.NET).</summary>
public sealed record FileUpload(Stream Content, string FileName, string ContentType, long Length);

public sealed record StoredFile(string Url, string FileName, string ContentType, long Size);

/// <summary>Quy tắc chung cho file upload.</summary>
public static class FileRules
{
    public const long MaxImageBytes = 5 * 1024 * 1024;
    public const long MaxDocumentBytes = 10 * 1024 * 1024;

    public static readonly IReadOnlySet<string> ImageContentTypes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "image/jpeg", "image/png", "image/webp" };

    public static readonly IReadOnlySet<string> DocumentContentTypes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "image/jpeg", "image/png", "image/webp", "application/pdf" };
}
