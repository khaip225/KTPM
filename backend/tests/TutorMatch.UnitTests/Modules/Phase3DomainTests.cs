using TutorMatch.Modules.Analytics.Application;
using TutorMatch.Modules.Billing.Application;
using TutorMatch.Modules.Billing.Contracts;
using TutorMatch.Modules.Billing.Domain;
using TutorMatch.Modules.Chat.Domain;
using TutorMatch.Modules.Chat.Infrastructure;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Matching.Contracts;
using TutorMatch.Modules.Moderation.Application;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.Modules.Reviews.Contracts;
using TutorMatch.Modules.Reviews.Domain;
using TutorMatch.Modules.Support.Domain;

namespace TutorMatch.UnitTests.Modules;

/// <summary>Billing: Strategy hoa hồng, nhắc hạn, xác nhận 2 phía (FR-PAY, FR-COM).</summary>
public class BillingDomainTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void FirstMonthPercentage_Is12PercentOfFirstMonthRevenue()
    {
        var quote = new FirstMonthPercentagePolicy(new BillingOptions()).Quote(200_000, 8);
        quote.BaseAmount.ShouldBe(1_600_000);
        quote.Rate.ShouldBe(0.12m);
        Commission.Create(1, 2, 3, quote.BaseAmount, quote.Rate, quote.PolicyName, new DateOnly(2026, 12, 14), Now).Amount.ShouldBe(192_000);
    }

    [Theory]
    [InlineData(100_000, 8, 0.12)]
    [InlineData(300_000, 8, 0.10)]
    [InlineData(700_000, 8, 0.08)]
    public void Tiered_LowersRate_ForHigherRevenue(decimal fee, int sessions, decimal expected) =>
        new TieredPolicy().Quote(fee, sessions).Rate.ShouldBe(expected);

    [Fact]
    public void PolicyResolver_PicksConfiguredPolicy_FallsBackToDefault()
    {
        ICommissionPolicy[] all = [new FirstMonthPercentagePolicy(new BillingOptions()), new TieredPolicy()];
        new CommissionPolicyResolver(all, new BillingOptions { CommissionPolicy = "Tiered" }).Current.ShouldBeOfType<TieredPolicy>();
        new CommissionPolicyResolver(all, new BillingOptions { CommissionPolicy = "Unknown" }).Current.ShouldBeOfType<FirstMonthPercentagePolicy>();
    }

    [Fact]
    public void TuitionReminder_StagesSentOnce_ThenOverdue()
    {
        var due = new DateOnly(2026, 12, 10);
        var p = TuitionPayment.Create(1, 2, 3, "2026-12", 4, 800_000, due, null, Now);

        p.NextReminder(due.AddDays(-5)).ShouldBeNull();
        p.NextReminder(due.AddDays(-3)).ShouldBe(ReminderStages.BeforeDue);
        p.NextReminder(due.AddDays(-2)).ShouldBeNull(); // không nhắc trùng
        p.NextReminder(due).ShouldBe(ReminderStages.DueToday);
        p.NextReminder(due.AddDays(1)).ShouldBe(ReminderStages.Overdue);
        p.Status.ShouldBe(PaymentStatus.Overdue);
    }

    [Fact]
    public void Tuition_StudentConfirm_ThenTutorConfirm_Paid_NoMoreReminders()
    {
        var p = TuitionPayment.Create(1, 2, 3, "2026-12", 4, 800_000, new DateOnly(2026, 12, 10), null, Now);
        p.ConfirmByStudent(Now).IsSuccess.ShouldBeTrue();
        p.Status.ShouldBe(PaymentStatus.StudentConfirmed);
        p.NextReminder(new DateOnly(2026, 12, 20)).ShouldBeNull();
        p.ConfirmByTutor(Now).IsSuccess.ShouldBeTrue();
        p.Status.ShouldBe(PaymentStatus.Paid);
        p.ConfirmByTutor(Now).IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(28, true)]
    [InlineData(29, false)]
    public void BillingDay_MustBe1To28(int day, bool ok) =>
        ClassBilling.Start(1, 2, 3, 4, 200_000, Now).SetBillingDay(day).IsSuccess.ShouldBe(ok);

    [Fact]
    public void Commission_MarkPaidTwice_Fails()
    {
        var c = Commission.Create(1, 2, 3, 1_000_000, 0.12m, "x", new DateOnly(2026, 12, 1), Now);
        c.MarkPaid(99, Now).IsSuccess.ShouldBeTrue();
        c.MarkPaid(99, Now).IsFailure.ShouldBeTrue();
        c.NextReminder(new DateOnly(2027, 1, 1)).ShouldBeNull();
    }
}

/// <summary>Reviews: điểm 4 tiêu chí, kiểm duyệt; Support ticket; Chat room/presence.</summary>
public class ReviewsSupportChatDomainTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Review_RatingIsAverageOfFourCriteria()
    {
        var r = Review.Write(1, 2, 3, 5, 4, 5, 4, "  Tốt  ", anonymous: true, Now);
        r.Rating.ShouldBe(4.5m);
        r.Content.ShouldBe("Tốt");
        r.Status.ShouldBe(ReviewStatus.Published);
        r.HoldForReview("spam");
        r.Status.ShouldBe(ReviewStatus.PendingReview);
    }

    [Fact]
    public void Ticket_AdminReply_MovesToInProgress_UserReplyReopensResolved_ClosedRejectsMessages()
    {
        var t = SupportTicket.Open(5, "Lỗi", TicketCategory.Payment, "Chưa nhận tiền", null, Now);
        t.Priority.ShouldBe(TicketPriority.High); // thanh toán → ưu tiên cao
        t.AddMessage(1, fromAdmin: true, "Đang kiểm tra", null, Now).IsSuccess.ShouldBeTrue();
        t.Status.ShouldBe(TicketStatus.InProgress);
        t.AssignedAdminId.ShouldBe(1);

        t.Update(TicketStatus.Resolved, null, 1, Now);
        t.AddMessage(5, fromAdmin: false, "Vẫn lỗi", null, Now);
        t.Status.ShouldBe(TicketStatus.InProgress);

        t.CloseByOwner(Now);
        t.AddMessage(5, false, "x", null, Now).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void ChatRoom_NormalizesPair_AndTracksReadState()
    {
        var room = ChatRoom.Between(9, 4, Now);
        (room.UserAId, room.UserBId).ShouldBe((4L, 9L));
        room.Other(4).ShouldBe(9);
        var msg = room.Post(4, "Xin chào", null, Now);
        msg.Preview.ShouldBe("Xin chào");
        room.Members.Single(m => m.UserId == 4).LastReadAt.ShouldBe(Now);
        room.Members.Single(m => m.UserId == 9).LastReadAt.ShouldBeNull();
    }

    [Fact]
    public void Presence_CountsConnections_PerUser()
    {
        var p = new PresenceTracker();
        p.Connected(7).ShouldBeTrue();      // lần đầu → online
        p.Connected(7).ShouldBeFalse();     // tab thứ 2
        p.Disconnected(7).ShouldBeFalse();  // vẫn còn 1 tab
        p.IsOnline(7).ShouldBeTrue();
        p.Disconnected(7).ShouldBeTrue();   // tab cuối → offline
        p.IsOnline(7).ShouldBeFalse();
    }
}

/// <summary>Moderation: phân tích sắc thái (Strategy) & che thông tin liên hệ (BR-01).</summary>
public class SentimentAndMaskTests
{
    private readonly RuleBasedSentimentAnalyzer _analyzer = new();

    [Fact]
    public async Task FiveStars_WithNegativeText_IsSuspicious()
    {
        var r = await _analyzer.AnalyzeAsync("Thầy dạy tệ, hay đến muộn, rất thất vọng", 5, CancellationToken.None);
        r.IsSuspicious.ShouldBeTrue();
        r.Score.ShouldBeLessThan(0);
    }

    [Fact]
    public async Task PositiveText_MatchingStars_IsFine()
    {
        var r = await _analyzer.AnalyzeAsync("Cô rất nhiệt tình, dễ hiểu, em tiến bộ nhiều", 5, CancellationToken.None);
        r.IsSuspicious.ShouldBeFalse();
        r.Score.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task NegatedPositive_CountsAsNegative()
    {
        var r = await _analyzer.AnalyzeAsync("Thầy không nhiệt tình", 1, CancellationToken.None);
        r.Score.ShouldBeLessThan(0);
        r.IsSuspicious.ShouldBeFalse();
    }

    [Fact]
    public async Task RepeatedCharacters_IsSpam() =>
        (await _analyzer.AnalyzeAsync("hayyyyyyyyy quá", 4, CancellationToken.None)).IsSuspicious.ShouldBeTrue();

    [Fact]
    public void Mask_ReplacesAllMatches()
    {
        var service = new ContentScreeningService([new PhoneNumberRule(), new EmailRule()]);
        var text = "Gọi 0905123456 hoặc mail a@b.com";
        var screening = service.Screen(text);
        var masked = service.Mask(text, screening.Matches);
        masked.ShouldNotContain("0905123456");
        masked.ShouldNotContain("a@b.com");
        masked.ShouldContain("***");
    }
}

/// <summary>Analytics: các luật gợi ý vận hành và gợi ý cho gia sư.</summary>
public class InsightRuleTests
{
    private static PlatformSnapshot Snapshot(int openMath = 5, int mathTutors = 1, decimal overdue = 0) => new(
        new UserStats(10, 5, 4, 1, 4, 2, new Dictionary<string, int>(), new Dictionary<string, int>()),
        new MatchingStats(10, openMath, 2, 0, 3, 1,
            new Dictionary<long, int> { [1] = openMath }, new Dictionary<long, int> { [1] = 10 },
            new Dictionary<int, int> { [20] = 6, [9] = 1 }, new Dictionary<long, decimal> { [1] = 200_000 }),
        new ClassroomStats(3, new Dictionary<string, int>(), new Dictionary<long, int>(), new Dictionary<int, int>(), new Dictionary<string, int>()),
        new RevenueStats(0, 0, overdue, 0, new Dictionary<string, decimal>(), new Dictionary<string, decimal>()),
        new ReviewStats(0, 0, 0, 0, 0),
        0,
        new Dictionary<long, int> { [1] = mathTutors },
        new Dictionary<long, string> { [1] = "Toán học" });

    [Fact]
    public void SupplyDemand_FlagsSubjectsWithTooFewTutors()
    {
        new SupplyDemandRule().Evaluate(Snapshot()).ShouldContain(i => i.Title.Contains("Toán học"));
        new SupplyDemandRule().Evaluate(Snapshot(openMath: 2, mathTutors: 5)).ShouldBeEmpty();
    }

    [Fact]
    public void PeakHour_ReportsBusiestHour() =>
        new PeakHourRule().Evaluate(Snapshot()).Single().Title.ShouldContain("20h");

    [Fact]
    public void Commission_OverdueRaisesDanger() =>
        new CommissionRule().Evaluate(Snapshot(overdue: 500_000)).Single().Severity.ShouldBe("danger");

    [Fact]
    public void TutorAdvisor_WarnsWhenFeeAboveMarket()
    {
        var tutor = new TutorCandidate(1, "A", null, null, null, null, null, null, 2, 300_000, 0, 0, 1, false, true, "Both", null, null, null, [1]);
        var teaching = new TutorTeachingStats(0, 0, 0, [], new Dictionary<string, decimal>(), 0, 0, new Dictionary<int, int>());
        var tips = TutorAdvisor.Advise(tutor, Snapshot().Matching, teaching, new Dictionary<long, string> { [1] = "Toán học" }).ToList();
        tips.ShouldContain(i => i.Title.Contains("cao hơn thị trường"));
        tips.ShouldContain(i => i.Title.Contains("Chưa có đánh giá"));
    }
}
