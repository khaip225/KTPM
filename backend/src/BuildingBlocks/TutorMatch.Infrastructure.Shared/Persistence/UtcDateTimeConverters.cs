using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TutorMatch.Infrastructure.Shared.Persistence;

/// <summary>
/// Ghi: chuyển giờ địa phương (nếu có) sang UTC. Đọc: gắn DateTimeKind.Utc cho giá trị lấy từ DB.
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

public sealed class NullableUtcDateTimeConverter() : ValueConverter<DateTime?, DateTime?>(
    v => v == null
        ? null
        : v.Value.Kind == DateTimeKind.Local ? v.Value.ToUniversalTime() : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc),
    v => v == null ? null : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc));
