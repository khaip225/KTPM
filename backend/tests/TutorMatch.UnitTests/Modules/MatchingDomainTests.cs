using Microsoft.Extensions.Options;
using TutorMatch.Modules.Matching.Application.Ranking;
using TutorMatch.Modules.Matching.Domain;
using TutorMatch.Modules.Moderation.Application;
using TutorMatch.Modules.Profiles.Contracts;

namespace TutorMatch.UnitTests.Modules;

/// <summary>Vòng đời bài đăng (BR-02, FR-MATCH-04), xếp hạng gia sư (Strategy) và chuỗi kiểm duyệt (CoR).</summary>
public class MatchingDomainTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc);

    private static StudentPost NewPost(IReadOnlyList<string>? moderation = null) =>
        StudentPost.Create(1, 10, "Tìm gia sư Toán", "Lớp 9", 200_000, null, null, null, null, null,
            TeachingMode.Both, wantsTrial: true, moderation ?? [], Now);

    private static void GiveIds(StudentPost post)
    {
        // Mô phỏng Id do DB cấp cho các đơn ứng tuyển.
        var id = 1L;
        foreach (var a in post.Applications)
            typeof(TutorApplication).BaseType!.GetProperty("Id")!.SetValue(a, id++);
    }

    [Fact]
    public void FlaggedContent_GoesToPendingReview_CleanContent_IsOpen()
    {
        NewPost().Status.ShouldBe(PostStatus.Open);
        NewPost(["Chứa số điện thoại"]).Status.ShouldBe(PostStatus.PendingReview);
    }

    [Fact]
    public void Accept_MatchesPost_AndRejectsOtherApplicants_BR02()
    {
        var post = NewPost();
        post.Apply(100, "A", null, Now).IsSuccess.ShouldBeTrue();
        post.Apply(200, "B", null, Now).IsSuccess.ShouldBeTrue();
        GiveIds(post);
        var chosen = post.Applications.Single(a => a.TutorUserId == 100);

        post.Accept(chosen.Id, studentUserId: 1, Now).IsSuccess.ShouldBeTrue();

        post.Status.ShouldBe(PostStatus.Matched);
        post.MatchedTutorUserId.ShouldBe(100);
        post.Applications.Single(a => a.TutorUserId == 200).Status.ShouldBe(ApplicationStatus.Rejected);
        post.DomainEvents.Single().ShouldBeOfType<PostMatchedDomainEvent>();
    }

    [Fact]
    public void Apply_Rules_OwnPost_Duplicate_NotOpen()
    {
        var post = NewPost();
        post.Apply(1, null, null, Now).Error.Code.ShouldBe("Post.ApplyOwn");
        post.Apply(100, null, null, Now).IsSuccess.ShouldBeTrue();
        post.Apply(100, null, null, Now).Error.Code.ShouldBe("Post.AlreadyApplied");
        post.Apply(300, null, null, Now.AddDays(15)).Error.Code.ShouldBe("Post.NotOpen");
    }

    [Fact]
    public void OnlyOwner_CanAccept()
    {
        var post = NewPost();
        post.Apply(100, null, null, Now);
        GiveIds(post);

        post.Accept(post.Applications.First().Id, studentUserId: 999, Now).Error.Code.ShouldBe("Post.NotOwner");
    }

    [Fact]
    public void Expire_OnlyWhenOverdue_AndNobodyApplied()
    {
        var empty = NewPost();
        empty.TryExpire(Now.AddDays(13)).ShouldBeFalse();
        empty.TryExpire(Now.AddDays(14)).ShouldBeTrue();
        empty.Status.ShouldBe(PostStatus.Expired);

        var withApplicant = NewPost();
        withApplicant.Apply(100, null, null, Now);
        withApplicant.TryExpire(Now.AddDays(30)).ShouldBeFalse();
    }

    [Fact]
    public void Reopen_AfterMatch_ReturnsPostToOpen_FRMATCH04()
    {
        var post = NewPost();
        post.Apply(100, null, null, Now);
        GiveIds(post);
        post.Accept(post.Applications.First().Id, 1, Now);

        post.Reopen(Now.AddDays(13)).IsSuccess.ShouldBeTrue();

        post.Status.ShouldBe(PostStatus.Open);
        post.MatchedTutorUserId.ShouldBeNull();
        post.ExpiresAt.ShouldBeGreaterThanOrEqualTo(Now.AddDays(20));
        post.Applications.First().Status.ShouldBe(ApplicationStatus.Withdrawn);
    }

    // ------------------------- Ranking (Strategy) -------------------------
    private static TutorCandidate Tutor(long id, decimal fee, decimal rating, int reviews, decimal lat, decimal lng,
        string mode = "Both", bool trusted = true, int exp = 3) =>
        new(id, $"T{id}", null, null, null, null, lat, lng, exp, fee, rating, reviews, 90, trusted, trusted, mode,
            null, null, null, [10]);

    private static TutorRanker Ranker()
    {
        var options = Options.Create(new MatchingOptions());
        return new TutorRanker(
            [new DistanceScoring(options), new RatingScoring(), new FeeScoring(), new ResponseScoring(), new ExperienceScoring()],
            options);
    }

    [Fact]
    public void Ranker_PrefersCloser_WhenOtherFactorsEqual()
    {
        var near = Tutor(1, 200_000, 4.8m, 20, 16.0678m, 108.2208m);
        var far = Tutor(2, 200_000, 4.8m, 20, 16.0030m, 108.2510m); // ~8 km

        var ranked = Ranker().Rank([far, near], new MatchContext(10, 200_000, 16.0678m, 108.2208m, TeachingMode.Offline));

        ranked[0].Tutor.UserId.ShouldBe(1);
        ranked[0].DistanceKm.ShouldBe(0);
        ranked[1].DistanceKm!.Value.ShouldBeInRange(6m, 10m);
    }

    [Fact]
    public void Ranker_NewTutorWithoutReviews_IsNotAboveProvenTutor()
    {
        var proven = Tutor(1, 200_000, 4.7m, 30, 16m, 108m);
        var newbie = Tutor(2, 200_000, 5m, 1, 16m, 108m, trusted: false);

        var ranked = Ranker().Rank([newbie, proven], new MatchContext(Budget: 200_000));

        ranked[0].Tutor.UserId.ShouldBe(1);
    }

    [Fact]
    public void FeeScore_DropsWhenOverBudget()
    {
        var score = new FeeScoring();
        var ctx = new MatchContext(Budget: 200_000);

        score.Score(Tutor(1, 150_000, 4, 5, 0, 0), ctx).ShouldBe(100);
        score.Score(Tutor(1, 300_000, 4, 5, 0, 0), ctx).ShouldBe(50);
        score.Score(Tutor(1, 450_000, 4, 5, 0, 0), ctx).ShouldBe(0);
    }

    [Fact]
    public void Geo_Haversine_DaNangDistrictsAreAFewKmApart()
    {
        // Hải Châu → Ngũ Hành Sơn
        Geo.DistanceKm(16.0678m, 108.2208m, 16.0030m, 108.2510m)!.Value.ShouldBeInRange(7m, 9m);
        Geo.DistanceKm(null, 108m, 16m, 108m).ShouldBeNull();
    }

    // ------------------------- Moderation (Chain of Responsibility) -------------------------
    private static ContentScreeningService Screening() =>
        new([new BadWordRule(), new SocialLinkRule(), new EmailRule(), new PhoneNumberRule()]);

    [Theory]
    [InlineData("Liên hệ 0905 123 456 nhé", "điện thoại")]
    [InlineData("gọi +84.905.123.456", "điện thoại")]
    [InlineData("số không chín không năm một hai ba bốn năm sáu", "điện thoại")]
    [InlineData("mail: abc.xyz@gmail.com", "email")]
    [InlineData("kết bạn zalo hoặc facebook.com/abc", "mạng xã hội")]
    [InlineData("đồ lừa đảo", "không phù hợp")]
    public void Screening_FlagsViolations(string text, string reasonFragment)
    {
        var result = Screening().Screen(text);

        result.IsFlagged.ShouldBeTrue();
        result.Reasons.ShouldContain(r => r.Contains(reasonFragment));
    }

    [Theory]
    [InlineData("Con em học lớp 9, cần ôn thi vào 10, học phí 200000 một buổi")]
    [InlineData("Lịch học tối thứ 3 và thứ 5, từ 19h đến 21h")]
    [InlineData("")]
    public void Screening_AllowsNormalText(string text)
    {
        Screening().Screen(text).IsFlagged.ShouldBeFalse();
    }

    [Fact]
    public void Screening_ChainRunsAllRules_InOrder_CollectingEveryReason()
    {
        var result = Screening().Screen("gọi 0905123456 hoặc mail a@b.com");

        result.Reasons.Count.ShouldBe(2);
        result.Reasons[0].ShouldContain("điện thoại"); // PhoneNumberRule (Order 10) chạy trước EmailRule (20)
    }
}
