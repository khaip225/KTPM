using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Reviews.Contracts;
using TutorMatch.Modules.Reviews.Domain;

namespace TutorMatch.Modules.Reviews.Infrastructure;

internal sealed class ReviewsDbContext(DbContextOptions<ReviewsDbContext> options) : ModuleDbContext(options)
{
    protected override string Schema => ReviewsModule.SchemaName;

    public DbSet<Review> Reviews => Set<Review>();

    public DbSet<ReviewReport> Reports => Set<ReviewReport>();
}

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("reviews");
        builder.Property(r => r.Rating).HasPrecision(3, 2);
        builder.Property(r => r.SentimentScore).HasPrecision(3, 2);
        builder.Property(r => r.SentimentEngine).HasMaxLength(20);
        builder.Property(r => r.Content).HasMaxLength(1000);
        builder.Property(r => r.FlagReason).HasMaxLength(300);
        builder.Property(r => r.TutorReply).HasMaxLength(1000);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(r => new { r.StudentUserId, r.ClassId }).IsUnique();
        builder.HasIndex(r => new { r.TutorUserId, r.Status });
    }
}

internal sealed class ReviewReportConfiguration : IEntityTypeConfiguration<ReviewReport>
{
    public void Configure(EntityTypeBuilder<ReviewReport> builder)
    {
        builder.ToTable("review_reports");
        builder.Property(r => r.Reason).HasMaxLength(500).IsRequired();
        builder.Property(r => r.ResolutionNote).HasMaxLength(500);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(r => new { r.ReviewId, r.ReporterUserId }).IsUnique();
        builder.HasIndex(r => r.Status);
    }
}

/// <summary>FR-RATE-03: tính lại điểm trung bình gia sư sau mỗi thay đổi hiển thị → phát event cho Profiles.</summary>
internal sealed class RatingCalculator(ReviewsDbContext db, IEventBus eventBus)
{
    public async Task RecalculateAsync(long tutorUserId, CancellationToken ct)
    {
        var ratings = await db.Reviews.AsNoTracking()
            .Where(r => r.TutorUserId == tutorUserId && r.Status == ReviewStatus.Published)
            .Select(r => r.Rating).ToListAsync(ct);
        var avg = ratings.Count == 0 ? 0 : Math.Round(ratings.Average(), 2);
        await eventBus.PublishAsync(new TutorRatingChangedIntegrationEvent(tutorUserId, avg, ratings.Count), ct);
    }
}

internal sealed class ReviewsModuleApi(ReviewsDbContext db) : IReviewsModuleApi
{
    public async Task<ReviewStats> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var reviews = await db.Reviews.AsNoTracking().Select(r => new { r.Status, r.Rating }).ToListAsync(cancellationToken);
        var published = reviews.Where(r => r.Status == ReviewStatus.Published).ToList();
        return new ReviewStats(
            reviews.Count,
            reviews.Count(r => r.Status == ReviewStatus.Hidden),
            reviews.Count(r => r.Status == ReviewStatus.PendingReview),
            await db.Reports.CountAsync(r => r.Status == ReportStatus.Open, cancellationToken),
            published.Count == 0 ? 0 : Math.Round(published.Average(r => r.Rating), 2));
    }

    public async Task<IReadOnlyList<TutorRatingSummary>> GetTutorRatingsAsync(CancellationToken cancellationToken = default)
    {
        var published = await db.Reviews.AsNoTracking()
            .Where(r => r.Status == ReviewStatus.Published)
            .Select(r => new { r.TutorUserId, r.Rating })
            .ToListAsync(cancellationToken);
        return published
            .GroupBy(r => r.TutorUserId)
            .Select(g => new TutorRatingSummary(g.Key, Math.Round(g.Average(r => r.Rating), 2), g.Count()))
            .ToList();
    }
}
