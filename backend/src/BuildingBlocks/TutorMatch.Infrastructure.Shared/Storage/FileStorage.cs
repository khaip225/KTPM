using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TutorMatch.Application.Abstractions.Services;

namespace TutorMatch.Infrastructure.Shared.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>"Local" (mặc định, lưu vào wwwroot/uploads) hoặc "Cloudinary".</summary>
    public string Provider { get; init; } = "Local";

    public CloudinarySettings Cloudinary { get; init; } = new();

    public sealed class CloudinarySettings
    {
        public string CloudName { get; init; } = string.Empty;
        public string ApiKey { get; init; } = string.Empty;
        public string ApiSecret { get; init; } = string.Empty;
    }
}

/// <summary>Adapter lưu file trên ổ đĩa server, phục vụ qua /uploads (dùng khi dev).</summary>
internal sealed class LocalFileStorage(IWebHostEnvironment environment) : IFileStorage
{
    private const string PublicPrefix = "/uploads/";

    private string Root => Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "uploads");

    public async Task<StoredFile> SaveAsync(FileUpload file, string folder, CancellationToken cancellationToken = default)
    {
        var safeFolder = string.Concat(folder.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_'));
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        // Tên file ngẫu nhiên: không đoán được, không trùng, không dùng tên người dùng gửi lên (tránh path traversal).
        var storedName = $"{Guid.NewGuid():N}{extension}";
        var directory = Path.Combine(Root, safeFolder);
        Directory.CreateDirectory(directory);

        await using (var target = File.Create(Path.Combine(directory, storedName)))
        {
            await file.Content.CopyToAsync(target, cancellationToken);
        }

        return new StoredFile($"{PublicPrefix}{safeFolder}/{storedName}", file.FileName, file.ContentType, file.Length);
    }

    public Task DeleteAsync(string url, CancellationToken cancellationToken = default)
    {
        if (!url.StartsWith(PublicPrefix, StringComparison.Ordinal)) return Task.CompletedTask;

        var relative = url[PublicPrefix.Length..].Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(Root, relative));
        if (fullPath.StartsWith(Path.GetFullPath(Root), StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }
}

/// <summary>Adapter lưu file lên Cloudinary (SRS mục 6 — Storage).</summary>
internal sealed class CloudinaryFileStorage(IOptions<StorageOptions> options) : IFileStorage
{
    private readonly Cloudinary _cloudinary = new(new Account(
        options.Value.Cloudinary.CloudName, options.Value.Cloudinary.ApiKey, options.Value.Cloudinary.ApiSecret))
    {
        Api = { Secure = true },
    };

    public async Task<StoredFile> SaveAsync(FileUpload file, string folder, CancellationToken cancellationToken = default)
    {
        var uploadParams = new RawUploadParams
        {
            File = new FileDescription(file.FileName, file.Content),
            Folder = $"tutormatch/{folder}",
            UseFilename = false,
            UniqueFilename = true,
        };

        var result = await _cloudinary.UploadAsync(uploadParams, "auto", cancellationToken);
        if (result.Error is not null)
            throw new InvalidOperationException($"Upload Cloudinary thất bại: {result.Error.Message}");

        return new StoredFile(result.SecureUrl.ToString(), file.FileName, file.ContentType, file.Length);
    }

    public Task DeleteAsync(string url, CancellationToken cancellationToken = default) =>
        // Phase sau: lưu public_id để xoá; hiện chỉ giữ file (không ảnh hưởng nghiệp vụ).
        Task.CompletedTask;
}

public static class FileStorageExtensions
{
    public static IServiceCollection AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(StorageOptions.SectionName);
        services.Configure<StorageOptions>(section);

        var provider = section.Get<StorageOptions>()?.Provider ?? "Local";
        if (string.Equals(provider, "Cloudinary", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IFileStorage, CloudinaryFileStorage>();
        else
            services.AddSingleton<IFileStorage, LocalFileStorage>();

        return services;
    }
}
