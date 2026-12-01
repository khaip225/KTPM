using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Reviews.Contracts;
using TutorMatch.Modules.Reviews.Infrastructure;
using TutorMatch.Modules.Reviews.Infrastructure.Features;

namespace TutorMatch.Modules.Reviews;

/// <summary>
/// Module Reviews — Đánh giá 4 tiêu chí, ẩn danh, phản hồi của gia sư, báo cáo & kiểm duyệt (UC09, FR-RATE).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class ReviewsModule : IModule
{
    public const string ModuleName = "Reviews";
    public const string SchemaName = "reviews";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplicationFromAssembly(typeof(ReviewsModule).Assembly);
        services.AddModuleDbContext<ReviewsDbContext>(configuration, SchemaName);

        services.AddScoped<RatingCalculator>();
        services.AddScoped<ReviewMapper>();
        services.AddScoped<ReviewEligibility>();
        services.AddScoped<IReviewsModuleApi, ReviewsModuleApi>();
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<ReviewsDbContext>(cancellationToken);
}
