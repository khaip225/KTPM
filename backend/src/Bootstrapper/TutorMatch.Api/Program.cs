using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using Serilog;
using TutorMatch.Api;
using TutorMatch.Api.Infrastructure;
using TutorMatch.Infrastructure.Shared;
using TutorMatch.Infrastructure.Shared.BackgroundJobs;
using TutorMatch.Infrastructure.Shared.Modules;

var builder = WebApplication.CreateBuilder(args);

// ---------- Logging ----------
builder.Host.UseSerilog((context, services, logger) => logger
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

// ---------- Composition Root: hạ tầng chung (DI, JWT, storage...) + từng module ----------
var modules = ModuleCatalog.All;

builder.Services.AddSharedInfrastructure(builder.Configuration);
builder.Services.AddModules(builder.Configuration, modules);

builder.Services
    .AddControllers()
    .AddModuleControllers(modules);

// ---------- API docs (OpenAPI + Scalar UI, có nút Authorize để dán JWT) ----------
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "TutorMatch API";
        document.Info.Version = "v1";
        document.Info.Description = "Hệ thống Quản lý Gia sư & Học viên Thông minh — Modular Monolith, ASP.NET Core 10.";
        return Task.CompletedTask;
    });
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

// ---------- Lỗi → ProblemDetails ----------
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ---------- CORS (production; khi dev FE đi qua Vite proxy nên không cần) ----------
const string FrontendCorsPolicy = "Frontend";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy(FrontendCorsPolicy, policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

// ---------- Khởi tạo DB: migrate mọi module, rồi seed dữ liệu mẫu ----------
if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    await app.Services.InitializeModulesAsync(modules, seed: app.Configuration.GetValue("Seed:Enabled", false));
}

// ---------- Job định kỳ (Hangfire): nhắc lịch học, đóng bài đăng hết hạn... ----------
app.UseBackgroundJobs();

// ---------- HTTP pipeline ----------
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                 // /openapi/v1.json
    app.MapScalarApiReference();      // /scalar
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();                 // /uploads/... (ảnh đại diện, tài liệu khi dùng LocalFileStorage)
app.UseCors(FrontendCorsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapModuleEndpoints(modules);

// /health: app còn sống; /health/ready: sẵn sàng phục vụ (kết nối được SQL Server)
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(DependencyInjection.ReadyTag),
});

app.Run();

/// <summary>Để WebApplicationFactory trong IntegrationTests truy cập được.</summary>
public partial class Program;
