using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Reviews;

/// <summary>
/// Module Reviews — Đánh giá gia sư (4 tiêu chí), báo cáo review, badge (FR-RATE).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class ReviewsModule : IModule
{
    public const string ModuleName = "Reviews";
    public const string SchemaName = "review";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(ReviewsModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<ReviewsDbContext>(configuration, SchemaName);
        // services.AddScoped<IReviewsModuleApi, ReviewsModuleApi>();
    }
}
