using TutorMatch.Modules.Profiles.Domain;

namespace TutorMatch.UnitTests.Modules;

/// <summary>Vòng đời KYC (FR-KYC-02/03) và đồng bộ danh sách môn học của hồ sơ.</summary>
public class ProfilesDomainTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Kyc_SubmitThenApprove_GrantsTrustedBadge_AndRaisesEvent()
    {
        var tutor = TutorProfile.CreateFor(10);

        tutor.MarkKycSubmitted(Now).IsSuccess.ShouldBeTrue();
        tutor.KycStatus.ShouldBe(KycStatus.Pending);

        tutor.ApproveKyc(Now).IsSuccess.ShouldBeTrue();

        tutor.IsKycVerified.ShouldBeTrue();
        tutor.TrustedBadge.ShouldBeTrue();
        tutor.DomainEvents.Single().ShouldBeOfType<TutorKycReviewedDomainEvent>().Approved.ShouldBeTrue();
    }

    [Fact]
    public void Kyc_CannotApprove_WhenNothingSubmitted()
    {
        var tutor = TutorProfile.CreateFor(10);

        tutor.ApproveKyc(Now).Error.Code.ShouldBe("Kyc.NotPending");
        tutor.IsKycVerified.ShouldBeFalse();
    }

    [Fact]
    public void Kyc_Reject_StoresReason_AndAllowsResubmission()
    {
        var tutor = TutorProfile.CreateFor(10);
        tutor.MarkKycSubmitted(Now);

        tutor.RejectKyc("  Ảnh CCCD bị mờ  ", Now).IsSuccess.ShouldBeTrue();
        tutor.KycStatus.ShouldBe(KycStatus.Rejected);
        tutor.KycRejectReason.ShouldBe("Ảnh CCCD bị mờ");

        tutor.MarkKycSubmitted(Now.AddDays(1)).IsSuccess.ShouldBeTrue();
        tutor.KycStatus.ShouldBe(KycStatus.Pending);
        tutor.KycRejectReason.ShouldBeNull();
    }

    [Fact]
    public void Kyc_ApprovedTutor_CannotSubmitAgain()
    {
        var tutor = TutorProfile.CreateFor(10);
        tutor.MarkKycSubmitted(Now);
        tutor.ApproveKyc(Now);

        tutor.MarkKycSubmitted(Now).Error.Code.ShouldBe("Kyc.AlreadyApproved");
    }

    [Fact]
    public void SetSubjects_KeepsExisting_AddsNew_RemovesUnselected()
    {
        var tutor = TutorProfile.CreateFor(10);
        tutor.SetSubjects([1, 2, 3], Now);
        var keptSubject = tutor.Subjects.Single(s => s.SubjectId == 2);

        tutor.SetSubjects([2, 3, 4, 4], Now.AddDays(1));

        tutor.Subjects.Select(s => s.SubjectId).OrderBy(x => x).ShouldBe([2, 3, 4]);
        tutor.Subjects.Single(s => s.SubjectId == 2).ShouldBeSameAs(keptSubject);
    }
}
