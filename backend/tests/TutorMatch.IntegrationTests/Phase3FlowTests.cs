using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Infrastructure.Shared.BackgroundJobs;

namespace TutorMatch.IntegrationTests;

/// <summary>
/// Luồng Phase 3–4 xuyên module bằng integration event:
/// Classroom → Billing (hoa hồng) → Notification; Reviews → Profiles (điểm) ; Reviews → Moderation → Reviews;
/// Chat (BR-01) ; Support → Notification ; Analytics (audit log, dashboard).
/// </summary>
[Collection(ApiCollection.Name)]
public class Phase3FlowTests(TutorMatchApiFactory factory)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ActiveClass_CreatesCommission_TuitionConfirmedBothSides_ReviewUpdatesRating()
    {
        var student = await factory.CreateAuthenticatedClientAsync("student@tutormatch.vn", "Student@123");
        var tutor = await factory.CreateAuthenticatedClientAsync("tutor4@tutormatch.vn", "Tutor@123");
        var admin = await factory.CreateAuthenticatedClientAsync("admin@tutormatch.vn", "Admin@123");
        var tutorId = await MyIdAsync(tutor);
        var classId = await OpenActiveClassAsync(student, tutor, tutorId);

        // ClassActivated → Billing: thu phí + hoa hồng 12% (8 buổi mặc định)
        var billing = await GetAsync(tutor, "/api/v1/billing/me");
        var cls = billing.GetProperty("classes").EnumerateArray().Single(c => c.GetProperty("classId").GetInt64() == classId);
        var fee = cls.GetProperty("feePerSession").GetDecimal();
        var commission = billing.GetProperty("commissions").EnumerateArray().Single(c => c.GetProperty("classId").GetInt64() == classId);
        commission.GetProperty("amount").GetDecimal().ShouldBe(Math.Round(fee * 8 * 0.12m));
        (await NotificationTitlesAsync(tutor)).ShouldContain("Phát sinh phí hoa hồng");

        // Kỳ học phí: học viên báo chuyển → gia sư xác nhận → Paid
        var payment = await ReadAsync(await tutor.PostAsJsonAsync($"/api/v1/billing/classes/{classId}/payments", new { sessions = 4 }));
        var paymentId = payment.GetProperty("id").GetInt64();
        payment.GetProperty("amount").GetDecimal().ShouldBe(fee * 4);
        (await student.PostAsync($"/api/v1/billing/payments/{paymentId}/confirm", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await tutor.PostAsync($"/api/v1/billing/payments/{paymentId}/confirm", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var after = await GetAsync(student, "/api/v1/billing/me");
        after.GetProperty("payments").EnumerateArray().Single(p => p.GetProperty("id").GetInt64() == paymentId)
            .GetProperty("status").GetString().ShouldBe("Paid");

        // Admin xác nhận hoa hồng
        var commissionId = commission.GetProperty("id").GetInt64();
        (await admin.PostAsync($"/api/v1/admin/billing/commissions/{commissionId}/mark-paid", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(admin, "/api/v1/admin/billing/revenue")).GetProperty("totalCommissionPaid").GetDecimal().ShouldBeGreaterThan(0);

        // Đánh giá → TutorRatingChanged → Profiles cập nhật điểm
        var review = await ReadAsync(await student.PostAsJsonAsync("/api/v1/reviews", new
        {
            classId, expertise = 5, method = 4, attitude = 5, punctuality = 4, content = "Thầy dạy rất dễ hiểu", isAnonymous = false,
        }));
        review.GetProperty("status").GetString().ShouldBe("Published");
        var profile = await GetAsync(factory.CreateClient(), $"/api/v1/tutors/{tutorId}");
        profile.GetProperty("totalReviews").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
        (await student.PostAsJsonAsync("/api/v1/reviews", new { classId, expertise = 5, method = 5, attitude = 5, punctuality = 5 }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task SuspiciousReview_GoesToModerationQueue_ApproveThenPublished()
    {
        var student = await factory.CreateAuthenticatedClientAsync("student@tutormatch.vn", "Student@123");
        var tutor = await factory.CreateAuthenticatedClientAsync("tutor3@tutormatch.vn", "Tutor@123");
        var admin = await factory.CreateAuthenticatedClientAsync("admin@tutormatch.vn", "Admin@123");
        var classId = await OpenActiveClassAsync(student, tutor, await MyIdAsync(tutor));

        var review = await ReadAsync(await student.PostAsJsonAsync("/api/v1/reviews", new
        {
            classId, expertise = 5, method = 5, attitude = 5, punctuality = 5, content = "Thầy dạy tệ, hay đến muộn, rất thất vọng",
        }));
        review.GetProperty("status").GetString().ShouldBe("PendingReview");
        var reviewId = review.GetProperty("id").GetInt64();

        var queue = await GetAsync(admin, "/api/v1/admin/moderation?status=Pending&type=Review");
        var item = queue.EnumerateArray().Single(i => i.GetProperty("targetId").GetInt64() == reviewId);
        (await admin.PostAsync($"/api/v1/admin/moderation/{item.GetProperty("id").GetInt64()}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var mine = await GetAsync(student, "/api/v1/reviews/mine");
        mine.EnumerateArray().Single(r => r.GetProperty("id").GetInt64() == reviewId).GetProperty("status").GetString().ShouldBe("Published");
    }

    [Fact]
    public async Task Chat_MasksContact_BeforeActiveClass_AndNotifiesOfflineRecipient()
    {
        var student = await factory.CreateAuthenticatedClientAsync("student@tutormatch.vn", "Student@123");
        var tutor = await factory.CreateAuthenticatedClientAsync("tutor7@tutormatch.vn", "Tutor@123");
        var tutorId = await MyIdAsync(tutor);

        var room = await ReadAsync(await student.PostAsJsonAsync("/api/v1/chat/rooms", new { userId = tutorId }));
        room.GetProperty("contactSharingAllowed").GetBoolean().ShouldBeFalse();
        var roomId = room.GetProperty("id").GetInt64();

        var msg = await ReadAsync(await student.PostAsJsonAsync($"/api/v1/chat/rooms/{roomId}/messages", new { content = "Zalo em 0905123456 nhé" }));
        msg.GetProperty("isMasked").GetBoolean().ShouldBeTrue();
        msg.GetProperty("content").GetString()!.ShouldNotContain("0905123456");

        // Gia sư không kết nối SignalR → nhận thông báo "Tin nhắn mới"
        (await NotificationTitlesAsync(tutor)).ShouldContain(t => t.StartsWith("Tin nhắn mới"));

        var rooms = await GetAsync(tutor, "/api/v1/chat/rooms");
        rooms.EnumerateArray().Single(r => r.GetProperty("id").GetInt64() == roomId).GetProperty("unreadCount").GetInt32().ShouldBeGreaterThan(0);
        var outsider = await factory.CreateAuthenticatedClientAsync("tutor2@tutormatch.vn", "Tutor@123");
        (await outsider.GetAsync($"/api/v1/chat/rooms/{roomId}/messages")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SupportTicket_AdminReply_NotifiesOwner_AndCampaignTargetsAudience()
    {
        var student = await factory.CreateAuthenticatedClientAsync("student@tutormatch.vn", "Student@123");
        var tutor = await factory.CreateAuthenticatedClientAsync("tutor2@tutormatch.vn", "Tutor@123");
        var admin = await factory.CreateAuthenticatedClientAsync("admin@tutormatch.vn", "Admin@123");

        using var form = new MultipartFormDataContent
        {
            { new StringContent("Không vào được lớp"), "title" }, { new StringContent("Class"), "category" }, { new StringContent("Link học lỗi"), "content" },
        };
        var ticket = await ReadAsync(await student.PostAsync("/api/v1/support/tickets", form));
        var ticketId = ticket.GetProperty("id").GetInt64();

        using var reply = new MultipartFormDataContent { { new StringContent("Đã gửi lại link"), "content" } };
        (await ReadAsync(await admin.PostAsync($"/api/v1/support/tickets/{ticketId}/messages", reply))).GetProperty("status").GetString().ShouldBe("InProgress");
        (await NotificationTitlesAsync(student)).ShouldContain($"Cập nhật yêu cầu hỗ trợ #{ticketId}");

        var title = $"Chỉ học viên {Guid.NewGuid():N}";
        (await admin.PostAsJsonAsync("/api/v1/admin/notifications/campaigns", new { title, content = "x", audience = "Students" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await NotificationTitlesAsync(student)).ShouldContain(title);
        (await NotificationTitlesAsync(tutor)).ShouldNotContain(title);

        (await student.PostAsJsonAsync("/api/v1/admin/notifications/campaigns", new { title, content = "x", audience = "All" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Analytics_AuditLogsCommands_AndDashboardsAggregate()
    {
        var admin = await factory.CreateAuthenticatedClientAsync("admin@tutormatch.vn", "Admin@123");
        var tutor = await factory.CreateAuthenticatedClientAsync("tutor2@tutormatch.vn", "Tutor@123");

        var logs = await GetAsync(admin, "/api/v1/admin/analytics/logs?take=200");
        logs.EnumerateArray().ShouldContain(l => l.GetProperty("action").GetString() == "Login");

        var dash = await GetAsync(admin, "/api/v1/admin/analytics/dashboard");
        dash.GetProperty("users").GetProperty("totalUsers").GetInt32().ShouldBeGreaterThan(0);
        dash.GetProperty("insights").ValueKind.ShouldBe(JsonValueKind.Array); // DB mới có thể chưa đủ dữ liệu để sinh gợi ý

        var ai = await GetAsync(admin, "/api/v1/admin/analytics/ai-insight");
        ai.GetProperty("engine").GetString().ShouldBe("rule-based"); // test không cấu hình Gemini → dùng thuật toán luật

        var tutorDash = await GetAsync(tutor, "/api/v1/tutor/dashboard");
        tutorDash.GetProperty("isKycVerified").GetBoolean().ShouldBeTrue();
        (await tutor.GetAsync("/api/v1/admin/analytics/dashboard")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BillingJobs_RunWithoutHangfire()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        foreach (var id in new[] { "billing.generate-tuition", "billing.reminders" })
        {
            var job = scope.ServiceProvider.GetServices<IRecurringJob>().Single(j => j.JobId == id);
            await Should.NotThrowAsync(() => job.ExecuteAsync(CancellationToken.None));
        }
    }

    // ------------------------------------------------------------------
    /// <summary>Học viên gửi yêu cầu (không học thử) → gia sư nhận → học viên xác nhận → lớp ACTIVE.</summary>
    private async Task<long> OpenActiveClassAsync(HttpClient student, HttpClient tutor, long tutorId)
    {
        var detail = await GetAsync(factory.CreateClient(), $"/api/v1/tutors/{tutorId}");
        var subjectId = detail.GetProperty("subjects")[0].GetProperty("id").GetInt64();
        var mode = detail.GetProperty("teachingMode").GetString() == "Offline" ? "Offline" : "Online";

        var request = await ReadAsync(await student.PostAsJsonAsync("/api/v1/class-requests", new
        {
            tutorUserId = tutorId, subjectId, teachingMode = mode, isTrial = false, address = "12 Lê Duẩn, Hải Châu, Đà Nẵng",
        }));
        await ReadAsync(await tutor.PostAsync($"/api/v1/class-requests/{request.GetProperty("id").GetInt64()}/accept", null));

        var classes = await GetAsync(student, "/api/v1/classes/mine");
        var classId = classes.EnumerateArray()
            .Where(c => c.GetProperty("tutor").GetProperty("id").GetInt64() == tutorId && c.GetProperty("status").GetString() == "Pending")
            .Max(c => c.GetProperty("id").GetInt64());
        (await ReadAsync(await student.PostAsync($"/api/v1/classes/{classId}/confirm", null)))
            .GetProperty("class").GetProperty("status").GetString().ShouldBe("Active");
        return classId;
    }

    private static async Task<List<string>> NotificationTitlesAsync(HttpClient client) =>
        (await GetAsync(client, "/api/v1/me/notifications?pageSize=100")).GetProperty("items").EnumerateArray()
            .Select(n => n.GetProperty("title").GetString()!).ToList();

    private static async Task<long> MyIdAsync(HttpClient client) =>
        (await GetAsync(client, "/api/v1/me")).GetProperty("id").GetInt64();

    private static async Task<JsonElement> GetAsync(HttpClient client, string url) => await ReadAsync(await client.GetAsync(url));

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.ShouldBeTrue(body);
        return JsonDocument.Parse(body).RootElement.Clone();
    }
}
