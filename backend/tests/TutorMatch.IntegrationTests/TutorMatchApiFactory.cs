using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;

namespace TutorMatch.IntegrationTests;

/// <summary>
/// Khởi động toàn bộ API trong bộ nhớ với một database RIÊNG cho test (xoá & tạo lại mỗi lần chạy),
/// không đụng tới database dev. CI có thể trỏ sang SQL Server khác qua biến môi trường TEST_SQL_CONNECTION.
/// </summary>
public sealed class TutorMatchApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string LocalDbConnection =
        @"Server=(localdb)\MSSQLLocalDB;Database=TutorMatchDb_IntegrationTests;Trusted_Connection=True;TrustServerCertificate=True";

    public static string ConnectionString { get; } =
        Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION") is { Length: > 0 } fromEnv ? fromEnv : LocalDbConnection;

    public TutorMatchApiFactory()
    {
        // Biến môi trường được đọc ngay khi WebApplication.CreateBuilder chạy → ghi đè chắc chắn trước khi module đăng ký DbContext.
        Environment.SetEnvironmentVariable("ConnectionStrings__Database", ConnectionString);
        Environment.SetEnvironmentVariable("Seed__DemoAccounts", "true");
        Environment.SetEnvironmentVariable("Otp__ExposeInResponse", "true");
        Environment.SetEnvironmentVariable("RateLimiting__AuthPerMinute", "1000");
        // Không chạy Hangfire trong test; job được gọi trực tiếp khi cần kiểm thử.
        Environment.SetEnvironmentVariable("BackgroundJobs__Enabled", "false");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development");

    public async Task InitializeAsync() => await DropDatabaseAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await DropDatabaseAsync();
    }

    /// <summary>Đăng nhập và trả về HttpClient đã gắn Bearer token.</summary>
    public async Task<HttpClient> CreateAuthenticatedClientAsync(string identifier, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier, password });
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private static async Task DropDatabaseAsync()
    {
        var builder = new SqlConnectionStringBuilder(ConnectionString);
        var database = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            IF DB_ID(N'{database}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{database}];
            END
            """;
        await command.ExecuteNonQueryAsync();
        SqlConnection.ClearAllPools();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<TutorMatchApiFactory>
{
    public const string Name = "api";
}

// ---------- DTO dùng trong test ----------
public sealed record AccountDto(long Id, string Email, string Phone, string Role, string Status, bool EmailVerified);

public sealed record AuthResponse(string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, DateTime RefreshTokenExpiresAt, AccountDto Account);

public sealed record OtpIssuedResponse(long AccountId, string Email, string Channel, DateTime ExpiresAt, string? DevOtp);

public sealed record ProblemDto(string? Title, int? Status, string? Detail, string? Code);
