using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Modules.Analytics;
using TutorMatch.Modules.Billing;
using TutorMatch.Modules.Catalog;
using TutorMatch.Modules.Chat;
using TutorMatch.Modules.Classroom;
using TutorMatch.Modules.Identity;
using TutorMatch.Modules.Matching;
using TutorMatch.Modules.Moderation;
using TutorMatch.Modules.Notification;
using TutorMatch.Modules.Profiles;
using TutorMatch.Modules.Reviews;
using TutorMatch.Modules.Support;

namespace TutorMatch.Api;

/// <summary>
/// Danh sách module được nạp vào host. Khai báo tường minh (không quét reflection)
/// để thấy rõ hệ thống gồm những module nào — muốn bật/tắt module chỉ cần sửa ở đây.
/// </summary>
public static class ModuleCatalog
{
    public static IReadOnlyList<IModule> All { get; } =
    [
        // Thứ tự = thứ tự seed dữ liệu: Profiles cần môn học của Catalog.
        new IdentityModule(),
        new CatalogModule(),
        new ProfilesModule(),
        new MatchingModule(),
        new ClassroomModule(),
        new BillingModule(),
        new ReviewsModule(),
        new ChatModule(),
        new NotificationModule(),
        new ModerationModule(),
        new SupportModule(),
        new AnalyticsModule(),
    ];
}
