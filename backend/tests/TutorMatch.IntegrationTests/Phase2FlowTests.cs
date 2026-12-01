using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Infrastructure.Shared.BackgroundJobs;
using TutorMatch.Modules.Classroom.Infrastructure;
using TutorMatch.Modules.Matching.Infrastructure;

namespace TutorMatch.IntegrationTests;

/// <summary>
/// Luồng Phase 2 xuyên module: Matching (bài đăng, ứng tuyển) → event → Classroom (lớp TRIAL → ACTIVE),
/// và các job định kỳ (nhắc lịch, đóng bài hết hạn) chạy trực tiếp không qua Hangfire.
/// </summary>
[Collection(ApiCollection.Name)]
public class Phase2FlowTests(TutorMatchApiFactory factory)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task SearchTutors_RanksSeededTutors_AndAppliesFilters()
    {
        var client = factory.CreateClient();
        var math = await SubjectAsync("MATH");

        using var ranked = JsonDocument.Parse(await client.GetStringAsync(
            $"/api/v1/tutors?subjectId={math}&latitude=16.0678&longitude=108.2208"));
        var items = ranked.RootElement.GetProperty("items");
        items.GetArrayLength().ShouldBeGreaterThanOrEqualTo(2);
        items[0].GetProperty("fullName").GetString().ShouldBe("Lê Thị Hồng Nhung");

        var scores = items.EnumerateArray().Select(t => t.GetProperty("matchScore").GetDecimal()).ToList();
        scores.ShouldBe(scores.OrderByDescending(s => s).ToList());
    }

    [Fact]
    public async Task PostApplyAccept_CreatesTrialClass_ThenConfirmActivates()
    {
        var student = await factory.CreateAuthenticatedClientAsync("student@tutormatch.vn", "Student@123");
        var tutor = await factory.CreateAuthenticatedClientAsync("tutor3@tutormatch.vn", "Tutor@123");
        var other = await factory.CreateAuthenticatedClientAsync("tutor5@tutormatch.vn", "Tutor@123");
        var eng = await SubjectAsync("ENG");

        var post = await ReadAsync(await student.PostAsJsonAsync("/api/v1/posts", new
        {
            subjectId = eng, title = $"Tìm gia sư tiếng Anh {Guid.NewGuid():N}", description = "Giao tiếp cơ bản", teachingMode = "Online",
        }));
        var postId = post.GetProperty("id").GetInt64();
        post.GetProperty("status").GetString().ShouldBe("Open");

        (await tutor.PostAsJsonAsync($"/api/v1/posts/{postId}/applications", new { message = "Mình dạy online" })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await other.PostAsJsonAsync($"/api/v1/posts/{postId}/applications", new { message = "Mình cũng dạy được" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var detail = JsonDocument.Parse(await student.GetStringAsync($"/api/v1/posts/{postId}")).RootElement;
        var tutorId = await MyIdAsync(tutor);
        var applicationId = detail.GetProperty("applications").EnumerateArray()
            .Single(a => a.GetProperty("tutorUserId").GetInt64() == tutorId).GetProperty("id").GetInt64();

        var accepted = await ReadAsync(await student.PostAsync($"/api/v1/posts/{postId}/applications/{applicationId}/accept", null));
        accepted.GetProperty("post").GetProperty("status").GetString().ShouldBe("Matched");
        accepted.GetProperty("applications").EnumerateArray()
            .Count(a => a.GetProperty("status").GetString() == "Rejected").ShouldBe(1);

        // Integration event MatchConfirmed → Classroom đã tạo lớp TRIAL
        var studentId = await MyIdAsync(student);
        var classes = JsonDocument.Parse(await tutor.GetStringAsync("/api/v1/classes/mine")).RootElement;
        var created = classes.EnumerateArray().Single(c => c.GetProperty("sourceType").GetString() == "Post"
                                                           && c.GetProperty("status").GetString() == "Trial"
                                                           && c.GetProperty("student").GetProperty("id").GetInt64() == studentId);
        var classId = created.GetProperty("id").GetInt64();

        var confirmed = await ReadAsync(await student.PostAsync($"/api/v1/classes/{classId}/confirm", null));
        confirmed.GetProperty("class").GetProperty("status").GetString().ShouldBe("Active");
    }

    [Fact]
    public async Task FlaggedPost_NeedsAdminApproval()
    {
        var student = await factory.CreateAuthenticatedClientAsync("student@tutormatch.vn", "Student@123");
        var admin = await factory.CreateAuthenticatedClientAsync("admin@tutormatch.vn", "Admin@123");
        var math = await SubjectAsync("MATH");

        var post = await ReadAsync(await student.PostAsJsonAsync("/api/v1/posts", new
        {
            subjectId = math, title = "Cần gia sư", description = "Gọi em số 0905123456", teachingMode = "Online",
        }));
        post.GetProperty("status").GetString().ShouldBe("PendingReview");

        var id = post.GetProperty("id").GetInt64();
        (await admin.PostAsync($"/api/v1/admin/posts/{id}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var after = JsonDocument.Parse(await student.GetStringAsync($"/api/v1/posts/{id}")).RootElement;
        after.GetProperty("post").GetProperty("status").GetString().ShouldBe("Open");
    }

    [Fact]
    public async Task ExpirationJob_ExpiresOldPostsWithoutApplicants()
    {
        var student = await factory.CreateAuthenticatedClientAsync("student@tutormatch.vn", "Student@123");
        var post = await ReadAsync(await student.PostAsJsonAsync("/api/v1/posts", new
        {
            subjectId = await SubjectAsync("LIT"), title = "Bài cũ", description = "Không ai ứng tuyển", teachingMode = "Online",
        }));
        var id = post.GetProperty("id").GetInt64();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MatchingDbContext>();
            await db.Posts.Where(p => p.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
        }

        await RunJobAsync("matching.expire-posts");

        var after = JsonDocument.Parse(await student.GetStringAsync($"/api/v1/posts/{id}")).RootElement;
        after.GetProperty("post").GetProperty("status").GetString().ShouldBe("Expired");
    }

    [Fact]
    public async Task ReminderJob_MarksSessionsDueWithin30Minutes()
    {
        var student = await factory.CreateAuthenticatedClientAsync("student@tutormatch.vn", "Student@123");
        var tutor = await factory.CreateAuthenticatedClientAsync("tutor6@tutormatch.vn", "Tutor@123");
        var request = await ReadAsync(await student.PostAsJsonAsync("/api/v1/class-requests", new
        {
            tutorUserId = await MyIdAsync(tutor), subjectId = await SubjectAsync("LIT"), teachingMode = "Online", isTrial = false,
        }));
        (await tutor.PostAsync($"/api/v1/class-requests/{request.GetProperty("id").GetInt64()}/accept", null)).EnsureSuccessStatusCode();

        var classId = JsonDocument.Parse(await tutor.GetStringAsync("/api/v1/classes/mine")).RootElement.EnumerateArray()
            .First(c => c.GetProperty("sourceType").GetString() == "Request").GetProperty("id").GetInt64();
        var start = DateTimeOffset.UtcNow.AddMinutes(20);
        (await tutor.PostAsJsonAsync($"/api/v1/classes/{classId}/sessions", new
        {
            slots = new[] { new { start, end = start.AddMinutes(60) } },
        })).EnsureSuccessStatusCode();

        // Thời gian đọc từ DB phải trả về dạng UTC có hậu tố "Z" (không thì FE hiển thị lệch múi giờ).
        var detail = JsonDocument.Parse(await tutor.GetStringAsync($"/api/v1/classes/{classId}")).RootElement;
        var startText = detail.GetProperty("sessions")[0].GetProperty("startTime").GetString()!;
        startText.ShouldEndWith("Z");
        DateTimeOffset.Parse(startText).ShouldBe(start, TimeSpan.FromSeconds(1));

        await RunJobAsync("classroom.session-reminders");

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClassroomDbContext>();
        var session = await db.Sessions.AsNoTracking().SingleAsync(s => s.ClassId == classId);
        session.Reminder30MinSentAt.ShouldNotBeNull();
    }

    // ------------------------------------------------------------------
    private async Task RunJobAsync(string jobId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var job = scope.ServiceProvider.GetServices<IRecurringJob>().Single(j => j.JobId == jobId);
        await job.ExecuteAsync(CancellationToken.None);
    }

    private async Task<long> SubjectAsync(string code)
    {
        var subjects = await factory.CreateClient().GetFromJsonAsync<List<SubjectDto>>("/api/v1/catalog/subjects", Json);
        return subjects!.Single(s => s.Code == code).Id;
    }

    private static async Task<long> MyIdAsync(HttpClient client) =>
        JsonDocument.Parse(await client.GetStringAsync("/api/v1/me")).RootElement.GetProperty("id").GetInt64();

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.ShouldBeTrue(body);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private sealed record SubjectDto(long Id, string Code);
}
