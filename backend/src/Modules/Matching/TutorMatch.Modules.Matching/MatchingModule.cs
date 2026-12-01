using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.BackgroundJobs;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Matching.Application;
using TutorMatch.Modules.Matching.Application.Ranking;
using TutorMatch.Modules.Matching.Application.Tutors;
using TutorMatch.Modules.Matching.Infrastructure;

namespace TutorMatch.Modules.Matching;

/// <summary>
/// Module Matching — Bài đăng tìm gia sư, ứng tuyển, đặt lịch trực tiếp, auto-ranking (FR-MATCH, FR-POST, BR-02).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class MatchingModule : IModule
{
    public const string ModuleName = "Matching";
    public const string SchemaName = "matching";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplicationFromAssembly(typeof(MatchingModule).Assembly);

        services.AddModuleDbContext<MatchingDbContext>(configuration, SchemaName);
        services.AddScoped<IMatchingUnitOfWork>(sp => sp.GetRequiredService<MatchingDbContext>());
        services.AddScoped<IStudentPostRepository, StudentPostRepository>();
        services.AddScoped<IClassRequestRepository, ClassRequestRepository>();
        services.AddScoped<IMatchingLogRepository, MatchingLogRepository>();
        services.AddScoped<IMatchingReadService, MatchingReadService>();
        services.AddScoped<TutorCardMapper>();
        services.AddScoped<TutorMatch.Modules.Matching.Contracts.IMatchingModuleApi, MatchingModuleApi>();

        // Strategy: các tiêu chí chấm điểm gia sư (FR-MATCH-02) — thứ tự không quan trọng, trọng số ở cấu hình.
        services.Configure<MatchingOptions>(configuration.GetSection(MatchingOptions.SectionName));
        services.AddSingleton<IScoringStrategy, DistanceScoring>();
        services.AddSingleton<IScoringStrategy, RatingScoring>();
        services.AddSingleton<IScoringStrategy, FeeScoring>();
        services.AddSingleton<IScoringStrategy, ResponseScoring>();
        services.AddSingleton<IScoringStrategy, ExperienceScoring>();
        services.AddSingleton<TutorRanker>();

        // Job định kỳ: bài đăng hết hạn (BR-02)
        services.AddRecurringJob<PostExpirationJob>();
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<MatchingDbContext>(cancellationToken);
}
