using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Analytics.Application;
using TutorMatch.Modules.Analytics.Contracts;
using TutorMatch.Modules.Analytics.Domain;
using TutorMatch.Modules.Billing.Contracts;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Matching.Contracts;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.Modules.Reviews.Contracts;
using TutorMatch.Modules.Support.Contracts;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Analytics.Infrastructure;

internal sealed class AnalyticsDbContext(DbContextOptions<AnalyticsDbContext> options) : ModuleDbContext(options)
{
    protected override string Schema => AnalyticsModule.SchemaName;

    public DbSet<SystemLog> Logs => Set<SystemLog>();
}

internal sealed class SystemLogConfiguration : IEntityTypeConfiguration<SystemLog>
{
    public void Configure(EntityTypeBuilder<SystemLog> builder)
    {
        builder.ToTable("system_logs");
        builder.Property(l => l.Action).HasMaxLength(100).IsRequired();
        builder.Property(l => l.Module).HasMaxLength(50).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.IpAddress).HasMaxLength(64);
        builder.HasIndex(l => new { l.UserId, l.CreatedAt });
        builder.HasIndex(l => l.CreatedAt);
    }
}

/// <summary>Ghi nhật ký (Adapter cho port IAuditTrail của tầng Application dùng chung).</summary>
internal sealed class AuditTrail(AnalyticsDbContext db, IDateTimeProvider clock) : IAuditTrail
{
    private static readonly Dictionary<string, string> Descriptions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Login"] = "Đăng nhập", ["Register"] = "Đăng ký tài khoản", ["Logout"] = "Đăng xuất", ["ChangePassword"] = "Đổi mật khẩu",
        ["UpdateMyProfile"] = "Cập nhật hồ sơ", ["CreatePost"] = "Đăng bài tìm gia sư", ["ApplyToPost"] = "Ứng tuyển bài đăng",
        ["AcceptApplication"] = "Chọn gia sư", ["CreateClassRequest"] = "Gửi yêu cầu đặt lịch", ["RespondClassRequest"] = "Phản hồi yêu cầu đặt lịch",
        ["WriteReview"] = "Viết đánh giá", ["SendMessage"] = "Gửi tin nhắn", ["CreateTicket"] = "Tạo yêu cầu hỗ trợ",
        ["ConfirmPayment"] = "Xác nhận học phí", ["ModeratePost"] = "Duyệt bài đăng", ["ReviewKyc"] = "Duyệt KYC",
        ["MarkCommissionPaid"] = "Xác nhận hoa hồng", ["SendCampaign"] = "Gửi thông báo hàng loạt", ["DecideModeration"] = "Quyết định kiểm duyệt",
    };

    public async Task RecordAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        // Không ghi thao tác "đọc tin/đánh dấu đã đọc" để log gọn.
        if (entry.Action.StartsWith("Mark", StringComparison.Ordinal) && entry.Action.Contains("Read", StringComparison.Ordinal)) return;
        if (entry.Action == "RefreshToken") return;

        db.Logs.Add(SystemLog.Record(entry.UserId, entry.Action, entry.Module,
            entry.Description ?? Descriptions.GetValueOrDefault(entry.Action), entry.IpAddress, clock.UtcNow));
        await db.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class AnalyticsModuleApi(AnalyticsDbContext db) : IAnalyticsModuleApi
{
    public async Task<IReadOnlyList<ActivityLogItem>> GetUserActivityAsync(long userId, int take = 20, CancellationToken cancellationToken = default) =>
        await db.Logs.AsNoTracking().Where(l => l.UserId == userId).OrderByDescending(l => l.CreatedAt).Take(Math.Clamp(take, 1, 200))
            .Select(l => new ActivityLogItem(l.Action, l.Module, l.Description, l.IpAddress, l.CreatedAt))
            .ToListAsync(cancellationToken);
}

/// <summary>Facade: gom số liệu từ contract của nhiều module thành một ảnh chụp (không truy cập DB module khác).</summary>
internal sealed class SnapshotBuilder(
    IProfilesModuleApi profiles,
    IMatchingModuleApi matching,
    IClassroomModuleApi classroom,
    IBillingModuleApi billing,
    IReviewsModuleApi reviews,
    ISupportModuleApi support,
    ICatalogModuleApi catalog)
{
    public async Task<PlatformSnapshot> BuildAsync(CancellationToken ct)
    {
        var users = await profiles.GetUserStatsAsync(ct);
        var match = await matching.GetStatsAsync(ct);
        var classes = await classroom.GetStatsAsync(ct);
        var subjectIds = match.PostsBySubject.Keys.Concat(classes.ActiveBySubject.Keys).Distinct().ToList();
        var subjects = (await catalog.GetSubjectsAsync(subjectIds, ct)).ToDictionary(s => s.Id, s => s.Name);

        return new PlatformSnapshot(
            users, match, classes,
            await billing.GetRevenueStatsAsync(ct),
            await reviews.GetStatsAsync(ct),
            await support.CountOpenTicketsAsync(ct),
            await profiles.CountTutorsBySubjectAsync(subjectIds, ct),
            subjects);
    }
}

// ================================= Admin dashboard =================================
internal sealed record NamedValue(string Name, decimal Value);

internal sealed record AdminDashboardDto(
    UserStats Users,
    MatchingStats Matching,
    ClassroomStats Classroom,
    RevenueStats Revenue,
    ReviewStats Reviews,
    int OpenTickets,
    IReadOnlyList<NamedValue> PostsBySubject,
    IReadOnlyList<NamedValue> ActiveClassesBySubject,
    IReadOnlyList<NamedValue> SupplyDemand,
    IReadOnlyList<Insight> Insights);

internal sealed record GetAdminDashboardQuery : IQuery<AdminDashboardDto>;

internal sealed class GetAdminDashboardHandler(SnapshotBuilder snapshots, IEnumerable<IInsightRule> rules)
    : IQueryHandler<GetAdminDashboardQuery, AdminDashboardDto>
{
    public async Task<Result<AdminDashboardDto>> Handle(GetAdminDashboardQuery q, CancellationToken cancellationToken)
    {
        var s = await snapshots.BuildAsync(cancellationToken);
        string Name(long id) => s.SubjectNames.GetValueOrDefault(id) ?? $"#{id}";

        return new AdminDashboardDto(
            s.Users, s.Matching, s.Classroom, s.Revenue, s.Reviews, s.OpenTickets,
            s.Matching.PostsBySubject.OrderByDescending(x => x.Value).Select(x => new NamedValue(Name(x.Key), x.Value)).ToList(),
            s.Classroom.ActiveBySubject.OrderByDescending(x => x.Value).Select(x => new NamedValue(Name(x.Key), x.Value)).ToList(),
            s.Matching.OpenPostsBySubject.Select(x => new NamedValue(Name(x.Key), x.Value - s.TutorsBySubject.GetValueOrDefault(x.Key)))
                .OrderByDescending(x => x.Value).ToList(),
            rules.SelectMany(r => r.Evaluate(s)).ToList());
    }
}

/// <summary>FR-DASH-ADMIN-03: nhận định bằng Gemini dựa trên số liệu tổng hợp (không gửi dữ liệu cá nhân).</summary>
internal sealed record AiInsightDto(bool Enabled, string Engine, string Text);

internal sealed record GetAiInsightQuery : IQuery<AiInsightDto>;

internal sealed class GetAiInsightHandler(SnapshotBuilder snapshots, IEnumerable<IInsightRule> rules, IAiTextGenerator ai)
    : IQueryHandler<GetAiInsightQuery, AiInsightDto>
{
    public async Task<Result<AiInsightDto>> Handle(GetAiInsightQuery q, CancellationToken cancellationToken)
    {
        var s = await snapshots.BuildAsync(cancellationToken);
        var insights = rules.SelectMany(r => r.Evaluate(s)).ToList();

        var fallback = new StringBuilder("Tóm tắt (thuật toán luật):\n");
        foreach (var i in insights) fallback.AppendLine($"• {i.Title}: {i.Detail}");

        if (!ai.IsEnabled) return new AiInsightDto(false, "rule-based", fallback.ToString());

        string Name(long id) => s.SubjectNames.GetValueOrDefault(id) ?? $"#{id}";
        var prompt = $"""
            Bạn là chuyên gia phân tích vận hành cho nền tảng kết nối gia sư tại Đà Nẵng. Số liệu tổng hợp (ẩn danh):
            - Người dùng: {s.Users.TotalUsers} (gia sư {s.Users.Tutors}, học viên {s.Users.Students}), KYC chờ duyệt {s.Users.PendingKyc}
            - Bài đăng: {s.Matching.TotalPosts}, đang mở {s.Matching.OpenPosts}, đã ghép {s.Matching.MatchedPosts}
            - Bài đăng theo môn: {string.Join(", ", s.Matching.PostsBySubject.Select(x => $"{Name(x.Key)}={x.Value}"))}
            - Gia sư theo môn: {string.Join(", ", s.TutorsBySubject.Select(x => $"{Name(x.Key)}={x.Value}"))}
            - Giờ đăng bài (giờ VN → số bài): {string.Join(", ", s.Matching.PostsByHourOfDay.OrderBy(x => x.Key).Select(x => $"{x.Key}h={x.Value}"))}
            - Lớp: {s.Classroom.TotalClasses}; trạng thái {string.Join(", ", s.Classroom.ByStatus.Select(x => $"{x.Key}={x.Value}"))}
            - Hoa hồng đã thu {s.Revenue.TotalCommissionPaid:N0}đ, chờ {s.Revenue.TotalCommissionPending:N0}đ, quá hạn {s.Revenue.TotalCommissionOverdue:N0}đ
            - Đánh giá TB {s.Reviews.AverageRating}/5 ({s.Reviews.TotalReviews} bài), báo cáo mở {s.Reviews.OpenReports}; ticket mở {s.OpenTickets}
            Hãy đưa ra 4-6 nhận định & đề xuất hành động cụ thể bằng tiếng Việt, dạng gạch đầu dòng ngắn gọn.
            """;
        var text = await ai.GenerateAsync(prompt, cancellationToken);
        return text is null ? new AiInsightDto(true, "rule-based", fallback.ToString()) : new AiInsightDto(true, "gemini", text);
    }
}

// ================================= Nhật ký hệ thống =================================
internal sealed record LogDto(long Id, long? UserId, string? UserName, string Action, string Module, string? Description, string? IpAddress, DateTime CreatedAt);

internal sealed record GetLogsQuery(long? UserId, string? Module, int Take) : IQuery<IReadOnlyList<LogDto>>;

internal sealed class GetLogsHandler(AnalyticsDbContext db, IProfilesModuleApi profiles) : IQueryHandler<GetLogsQuery, IReadOnlyList<LogDto>>
{
    public async Task<Result<IReadOnlyList<LogDto>>> Handle(GetLogsQuery q, CancellationToken cancellationToken)
    {
        var query = db.Logs.AsNoTracking();
        if (q.UserId is { } uid) query = query.Where(l => l.UserId == uid);
        if (!string.IsNullOrWhiteSpace(q.Module)) query = query.Where(l => l.Module == q.Module);

        var logs = await query.OrderByDescending(l => l.Id).Take(Math.Clamp(q.Take, 1, 500)).ToListAsync(cancellationToken);
        var users = await profiles.GetUsersAsync(logs.Where(l => l.UserId != null).Select(l => l.UserId!.Value).Distinct().ToList(), cancellationToken);

        IReadOnlyList<LogDto> result = logs.Select(l => new LogDto(l.Id, l.UserId,
            l.UserId is { } id ? users.GetValueOrDefault(id)?.FullName : null, l.Action, l.Module, l.Description, l.IpAddress, l.CreatedAt)).ToList();
        return Result.Success(result);
    }
}

// ================================= Dashboard gia sư =================================
internal sealed record TutorDashboardDto(
    TutorTeachingStats Teaching,
    TutorIncomeStats Income,
    decimal RatingAvg,
    int TotalReviews,
    bool IsKycVerified,
    IReadOnlyList<NamedValue> TodaySessions,
    IReadOnlyList<Insight> Suggestions);

internal sealed record GetTutorDashboardQuery : IQuery<TutorDashboardDto>;

internal sealed class GetTutorDashboardHandler(
    ICurrentUser currentUser,
    IClassroomModuleApi classroom,
    IBillingModuleApi billing,
    IMatchingModuleApi matching,
    IProfilesModuleApi profiles,
    ICatalogModuleApi catalog,
    IDateTimeProvider clock) : IQueryHandler<GetTutorDashboardQuery, TutorDashboardDto>
{
    public async Task<Result<TutorDashboardDto>> Handle(GetTutorDashboardQuery q, CancellationToken cancellationToken)
    {
        var me = currentUser.UserId!.Value;
        var now = clock.UtcNow;
        var teaching = await classroom.GetTutorStatsAsync(me, now, cancellationToken);
        var income = await billing.GetTutorIncomeAsync(me, now, cancellationToken);
        var market = await matching.GetStatsAsync(cancellationToken);
        var tutor = await profiles.GetTutorAsync(me, cancellationToken);

        var subjectIds = (tutor?.SubjectIds ?? []).Concat(teaching.TodaySessions.Select(s => s.SubjectId)).Distinct().ToList();
        var subjects = (await catalog.GetSubjectsAsync(subjectIds, cancellationToken)).ToDictionary(s => s.Id, s => s.Name);
        var students = await profiles.GetUsersAsync(teaching.TodaySessions.Select(s => s.StudentUserId).Distinct().ToList(), cancellationToken);

        // "Lịch dạy hôm nay": tên hiển thị = "HH:mm · Môn · Học viên"
        var today = teaching.TodaySessions.Select(s => new NamedValue(
            $"{s.StartTime.AddHours(7):HH:mm}–{s.EndTime.AddHours(7):HH:mm} · {subjects.GetValueOrDefault(s.SubjectId)} · " +
            $"{students.GetValueOrDefault(s.StudentUserId)?.FullName}", s.ClassId)).ToList();

        return new TutorDashboardDto(teaching, income, tutor?.RatingAvg ?? 0, tutor?.TotalReviews ?? 0, tutor?.IsKycVerified ?? false, today,
            TutorAdvisor.Advise(tutor, market, teaching, subjects).ToList());
    }
}
