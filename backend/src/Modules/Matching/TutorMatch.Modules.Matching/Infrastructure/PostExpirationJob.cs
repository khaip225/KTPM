using Microsoft.Extensions.Logging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.BackgroundJobs;
using TutorMatch.Modules.Matching.Application;
using TutorMatch.Modules.Matching.Domain;

namespace TutorMatch.Modules.Matching.Infrastructure;

/// <summary>
/// BR-02: mỗi giờ quét bài OPEN quá 14 ngày không có gia sư ứng tuyển → EXPIRED.
/// Kế thừa khung Template Method của RecurringJobBase.
/// </summary>
internal sealed class PostExpirationJob(
    IStudentPostRepository posts, IMatchingUnitOfWork unitOfWork, IDateTimeProvider clock, ILogger<PostExpirationJob> logger)
    : RecurringJobBase<StudentPost>(logger)
{
    public override string JobId => "matching.expire-posts";

    public override string Cron => "0 * * * *"; // đầu mỗi giờ

    protected override Task<IReadOnlyList<StudentPost>> LoadBatchAsync(CancellationToken cancellationToken) =>
        posts.GetExpirableAsync(clock.UtcNow, batchSize: 500, cancellationToken);

    protected override Task<bool> ProcessAsync(StudentPost post, CancellationToken cancellationToken) =>
        Task.FromResult(post.TryExpire(clock.UtcNow));

    protected override Task CommitAsync(CancellationToken cancellationToken) => unitOfWork.SaveChangesAsync(cancellationToken);
}
