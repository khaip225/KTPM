using System.Globalization;
using TutorMatch.Modules.Classroom.Domain;

namespace TutorMatch.Modules.Classroom.Application;

/// <summary>Buổi học nhập tay (giờ có kèm múi giờ).</summary>
internal sealed record SlotInput(DateTimeOffset Start, DateTimeOffset End);

/// <summary>
/// Lịch lặp hằng tuần, vd. "thứ 3 và thứ 5, 19:00, 90 phút, trong 8 tuần".
/// Giờ tính theo múi giờ của người dùng (TimeZoneOffsetMinutes, Việt Nam = 420).
/// </summary>
internal sealed record WeeklyPattern(
    DateOnly StartDate,
    IReadOnlyList<DayOfWeek> Days,
    string StartTime,
    int DurationMinutes,
    int Weeks,
    int TimeZoneOffsetMinutes = 420);

/// <summary>
/// Factory pattern: gom logic sinh danh sách buổi học (từ nhập tay hoặc lịch lặp) vào một chỗ,
/// trả về các TimeSlot UTC để aggregate kiểm tra quy tắc.
/// </summary>
internal static class ScheduleFactory
{
    public const int MaxSessionsPerRequest = 60;

    public static IReadOnlyList<TimeSlot> FromSlots(IEnumerable<SlotInput> slots) =>
        slots.Select(s => new TimeSlot(s.Start.UtcDateTime, s.End.UtcDateTime)).OrderBy(s => s.Start).ToList();

    public static IReadOnlyList<TimeSlot> Weekly(WeeklyPattern pattern)
    {
        var time = TimeOnly.ParseExact(pattern.StartTime, ["HH:mm", "H:mm", "HH:mm:ss"], CultureInfo.InvariantCulture);
        var offset = TimeSpan.FromMinutes(pattern.TimeZoneOffsetMinutes);
        var duration = TimeSpan.FromMinutes(pattern.DurationMinutes);
        var slots = new List<TimeSlot>();

        for (var week = 0; week < pattern.Weeks; week++)
        {
            foreach (var day in pattern.Days.Distinct())
            {
                var daysUntil = ((int)day - (int)pattern.StartDate.DayOfWeek + 7) % 7;
                var date = pattern.StartDate.AddDays(daysUntil + week * 7);
                var localStart = new DateTimeOffset(date.ToDateTime(time), offset);
                slots.Add(new TimeSlot(localStart.UtcDateTime, localStart.Add(duration).UtcDateTime));
            }
        }

        return slots.OrderBy(s => s.Start).ToList();
    }
}
