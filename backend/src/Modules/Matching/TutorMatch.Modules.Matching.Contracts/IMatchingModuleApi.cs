using TutorMatch.Application.Abstractions.Events;

namespace TutorMatch.Modules.Matching.Contracts;

/// <summary>Service contract (SOA) của module Matching.</summary>
public interface IMatchingModuleApi
{
    /// <summary>Số liệu cho dashboard (FR-DASH-ADMIN): bài đăng, tỷ lệ ghép thành công, nhu cầu theo môn.</summary>
    Task<MatchingStats> GetStatsAsync(CancellationToken cancellationToken = default);
}

public sealed record MatchingStats(
    int TotalPosts,
    int OpenPosts,
    int MatchedPosts,
    int PendingReviewPosts,
    int TotalRequests,
    int AcceptedRequests,
    IReadOnlyDictionary<long, int> OpenPostsBySubject,
    IReadOnlyDictionary<long, int> PostsBySubject,
    IReadOnlyDictionary<int, int> PostsByHourOfDay,
    IReadOnlyDictionary<long, decimal> MedianPreferredFeeBySubject);

/// <summary>Nguồn gốc của một lần ghép cặp.</summary>
public static class MatchSources
{
    public const string Post = "Post";
    public const string Request = "Request";
}

/// <summary>Ghép cặp thành công → Classroom tạo lớp (TRIAL nếu có học thử — FR-TRIAL-02).</summary>
public sealed record MatchConfirmedIntegrationEvent(
    string SourceType,
    long SourceId,
    long StudentUserId,
    long TutorUserId,
    long SubjectId,
    decimal TuitionFee,
    string TeachingMode,
    string? Address,
    bool WantsTrial,
    string? ScheduleNote) : IntegrationEvent;

/// <summary>Gia sư ứng tuyển vào bài đăng → báo cho học viên.</summary>
public sealed record ApplicationSubmittedIntegrationEvent(long PostId, string PostTitle, long StudentUserId, long TutorUserId) : IntegrationEvent;

/// <summary>BR-02: học viên chọn 1 gia sư → báo người được chọn và các gia sư bị từ chối.</summary>
public sealed record PostMatchedIntegrationEvent(
    long PostId, string PostTitle, long StudentUserId, long AcceptedTutorUserId, IReadOnlyList<long> RejectedTutorUserIds) : IntegrationEvent;

/// <summary>Học viên gửi yêu cầu đặt lịch trực tiếp → báo gia sư.</summary>
public sealed record ClassRequestCreatedIntegrationEvent(long RequestId, long StudentUserId, long TutorUserId, bool IsTrial) : IntegrationEvent;

/// <summary>Gia sư phản hồi yêu cầu → báo học viên.</summary>
public sealed record ClassRequestRespondedIntegrationEvent(
    long RequestId, long StudentUserId, long TutorUserId, bool Accepted, string? Reason) : IntegrationEvent;

/// <summary>Admin duyệt/từ chối bài trực tiếp ở màn Bài đăng → Moderation đóng mục trong hàng đợi.</summary>
public sealed record PostModeratedIntegrationEvent(long PostId, bool Approved) : IntegrationEvent;
