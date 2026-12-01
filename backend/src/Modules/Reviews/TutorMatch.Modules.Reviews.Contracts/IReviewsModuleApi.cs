using TutorMatch.Application.Abstractions.Events;

namespace TutorMatch.Modules.Reviews.Contracts;

/// <summary>Service contract của module Reviews (FR-RATE).</summary>
public interface IReviewsModuleApi
{
    Task<ReviewStats> GetStatsAsync(CancellationToken cancellationToken = default);

    /// <summary>Điểm trung bình & số đánh giá đã hiển thị của từng gia sư (nguồn sự thật cho hồ sơ gia sư).</summary>
    Task<IReadOnlyList<TutorRatingSummary>> GetTutorRatingsAsync(CancellationToken cancellationToken = default);
}

public sealed record TutorRatingSummary(long TutorUserId, decimal RatingAvg, int TotalReviews);

public sealed record ReviewStats(int TotalReviews, int HiddenReviews, int PendingReview, int OpenReports, decimal AverageRating);

/// <summary>FR-RATE-03: điểm trung bình / tổng số đánh giá của gia sư thay đổi → Profiles cập nhật hồ sơ & badge.</summary>
public sealed record TutorRatingChangedIntegrationEvent(long TutorUserId, decimal RatingAvg, int TotalReviews) : IntegrationEvent;

/// <summary>Có đánh giá mới hiển thị → báo gia sư.</summary>
public sealed record ReviewPublishedIntegrationEvent(long ReviewId, long TutorUserId, decimal Rating) : IntegrationEvent;
