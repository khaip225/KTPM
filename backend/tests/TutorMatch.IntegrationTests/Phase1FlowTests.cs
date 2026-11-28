using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace TutorMatch.IntegrationTests;

/// <summary>
/// Kiểm thử luồng nghiệp vụ Phase 1 xuyên 3 module (Identity → event → Profiles, Profiles → contract → Catalog).
/// </summary>
[Collection(ApiCollection.Name)]
public class Phase1FlowTests(TutorMatchApiFactory factory)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Register_VerifyOtp_CreatesProfileThroughIntegrationEvent()
    {
        var client = factory.CreateClient();
        var (email, phone) = UniqueContact();

        var register = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Học Viên Mới", email, phone, password = "Test1234", role = "STUDENT" });
        register.StatusCode.ShouldBe(HttpStatusCode.OK);
        var otp = (await register.Content.ReadFromJsonAsync<OtpIssuedResponse>())!;
        otp.DevOtp.ShouldNotBeNullOrEmpty();

        // Chưa xác thực OTP thì chưa được đăng nhập
        var earlyLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = email, password = "Test1234" });
        earlyLogin.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await earlyLogin.Content.ReadFromJsonAsync<ProblemDto>())!.Code.ShouldBe("Auth.NotVerified");

        var verify = await client.PostAsJsonAsync("/api/v1/auth/verify-otp", new { email, code = otp.DevOtp });
        verify.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await verify.Content.ReadFromJsonAsync<AuthResponse>())!;
        auth.Account.Status.ShouldBe("Active");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        using var me = JsonDocument.Parse(await client.GetStringAsync("/api/v1/me"));
        me.RootElement.GetProperty("fullName").GetString().ShouldBe("Học Viên Mới");
        me.RootElement.GetProperty("role").GetString().ShouldBe("STUDENT");
        me.RootElement.GetProperty("student").ValueKind.ShouldBe(JsonValueKind.Object);
    }

    [Fact]
    public async Task Register_InvalidData_ReturnsValidationProblem()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "", email = "khong-hop-le", phone = "123", password = "abc", role = "ADMIN" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = problem.RootElement.GetProperty("errors");
        foreach (var field in new[] { "FullName", "Email", "Phone", "Password", "Role" })
            errors.TryGetProperty(field, out _).ShouldBeTrue($"Thiếu lỗi cho {field}");
    }

    [Fact]
    public async Task Login_WrongPassword_FiveTimes_LocksAccount()
    {
        var client = factory.CreateClient();
        var (email, phone) = UniqueContact();
        var otp = await RegisterAsync(client, email, phone, "TUTOR");
        await client.PostAsJsonAsync("/api/v1/auth/verify-otp", new { email, code = otp.DevOtp });

        for (var i = 0; i < 5; i++)
            await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = email, password = "SaiMatKhau1" });

        var locked = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = email, password = "Test1234" });
        locked.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await locked.Content.ReadFromJsonAsync<ProblemDto>())!.Code.ShouldBe("Auth.LockedOut");
    }

    [Fact]
    public async Task RefreshToken_IsRotated_AndOldTokenCannotBeReused()
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = "student@tutormatch.vn", password = "Student@123" });
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;

        var refreshed = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = auth.RefreshToken });
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await refreshed.Content.ReadFromJsonAsync<AuthResponse>())!.RefreshToken.ShouldNotBe(auth.RefreshToken);

        var reused = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = auth.RefreshToken });
        reused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoints_RequireAdminRole()
    {
        (await factory.CreateClient().GetAsync("/api/v1/admin/users")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var tutor = await factory.CreateAuthenticatedClientAsync("tutor@tutormatch.vn", "Tutor@123");
        (await tutor.GetAsync("/api/v1/admin/users")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var admin = await factory.CreateAuthenticatedClientAsync("admin@tutormatch.vn", "Admin@123");
        (await admin.GetAsync("/api/v1/admin/users")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TutorProfile_SubjectsValidatedByCatalog_AndKycApprovedByAdmin()
    {
        var subjects = await factory.CreateClient().GetFromJsonAsync<List<SubjectDto>>("/api/v1/catalog/subjects", Json);
        var math = subjects!.Single(s => s.Code == "MATH");

        var tutor = await factory.CreateAuthenticatedClientAsync("tutor@tutormatch.vn", "Tutor@123");

        var invalid = await tutor.PutAsJsonAsync("/api/v1/me/tutor-profile",
            new { experienceYears = 2, teachingFee = 200000, teachingMode = "Both", subjectIds = new[] { 987654L } });
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var updated = await tutor.PutAsJsonAsync("/api/v1/me/tutor-profile",
            new { experienceYears = 2, teachingFee = 200000, teachingMode = "Both", subjectIds = new[] { math.Id } });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var upload = new MultipartFormDataContent
        {
            { new StringContent("IdCard"), "documentType" },
            { new ByteArrayContent([0x89, 0x50, 0x4E, 0x47]) { Headers = { ContentType = new("image/png") } }, "file", "cccd.png" },
        };
        (await tutor.PostAsync("/api/v1/me/kyc-documents", upload)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var admin = await factory.CreateAuthenticatedClientAsync("admin@tutormatch.vn", "Admin@123");
        using var me = JsonDocument.Parse(await tutor.GetStringAsync("/api/v1/me"));
        var tutorId = me.RootElement.GetProperty("id").GetInt64();

        (await admin.PostAsync($"/api/v1/admin/kyc/{tutorId}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var after = JsonDocument.Parse(await tutor.GetStringAsync("/api/v1/me"));
        var tutorProfile = after.RootElement.GetProperty("tutor");
        tutorProfile.GetProperty("isKycVerified").GetBoolean().ShouldBeTrue();
        tutorProfile.GetProperty("trustedBadge").GetBoolean().ShouldBeTrue();

        // Số gia sư dạy môn Toán lấy từ Profiles qua contract
        var adminSubjects = await admin.GetFromJsonAsync<List<SubjectDto>>($"/api/v1/admin/catalog/subjects?categoryId={math.CategoryId}", Json);
        adminSubjects!.Single(s => s.Id == math.Id).TutorCount.ShouldBeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public async Task AdminBansAccount_StatusSyncedToProfiles_AndLoginBlocked()
    {
        var client = factory.CreateClient();
        var (email, phone) = UniqueContact();
        var otp = await RegisterAsync(client, email, phone, "STUDENT");
        await client.PostAsJsonAsync("/api/v1/auth/verify-otp", new { email, code = otp.DevOtp });

        var admin = await factory.CreateAuthenticatedClientAsync("admin@tutormatch.vn", "Admin@123");
        (await admin.PutAsJsonAsync($"/api/v1/admin/accounts/{otp.AccountId}/status", new { status = "Banned" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        using var list = JsonDocument.Parse(await admin.GetStringAsync($"/api/v1/admin/users?search={Uri.EscapeDataString(email)}"));
        list.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe("Banned");

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = email, password = "Test1234" });
        login.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdminCatalog_CreateDuplicateSubject_ReturnsConflict()
    {
        var admin = await factory.CreateAuthenticatedClientAsync("admin@tutormatch.vn", "Admin@123");
        var categories = await admin.GetFromJsonAsync<List<CategoryDto>>("/api/v1/admin/catalog/categories", Json);
        var categoryId = categories!.First().Id;
        var code = $"T{Guid.NewGuid():N}"[..10];

        var created = await admin.PostAsJsonAsync("/api/v1/admin/catalog/subjects", new { categoryId, name = $"Môn {code}", code });
        created.StatusCode.ShouldBe(HttpStatusCode.OK);

        var duplicate = await admin.PostAsJsonAsync("/api/v1/admin/catalog/subjects", new { categoryId, name = $"Môn {code}", code = "OTHER1" });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    private static async Task<OtpIssuedResponse> RegisterAsync(HttpClient client, string email, string phone, string role)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Người Dùng Test", email, phone, password = "Test1234", role });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<OtpIssuedResponse>())!;
    }

    private static int _counter;

    private static (string Email, string Phone) UniqueContact()
    {
        var n = Interlocked.Increment(ref _counter);
        var suffix = $"{DateTime.UtcNow:HHmmssfff}{n}";
        return ($"user{suffix}@test.vn", $"09{suffix[^8..]}");
    }

    private sealed record SubjectDto(long Id, long CategoryId, string Name, string Code, int TutorCount);

    private sealed record CategoryDto(long Id, string Name);
}
