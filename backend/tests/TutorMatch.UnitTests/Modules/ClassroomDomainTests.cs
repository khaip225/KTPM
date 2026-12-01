using TutorMatch.Modules.Classroom.Application;
using TutorMatch.Modules.Classroom.Domain;

namespace TutorMatch.UnitTests.Modules;

/// <summary>State pattern vòng đời lớp (FR-TRIAL) và quy tắc xếp lịch (FR-SCHEDULE).</summary>
public class ClassroomDomainTests
{
    private const long Tutor = 10;
    private const long Student = 20;
    private static readonly DateTime Now = new(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc);

    private static TutorClass NewClass(bool trial = true) =>
        TutorClass.Open("Post", 1, Tutor, Student, 5, 200_000, "Both", null, null, trial, Now);

    private static TimeSlot Slot(int dayOffset, int hour = 12, int minutes = 90) =>
        new(Now.Date.AddDays(dayOffset).AddHours(hour), Now.Date.AddDays(dayOffset).AddHours(hour).AddMinutes(minutes));

    [Fact]
    public void Open_WithTrial_StartsInTrial_WithoutTrial_StartsPending()
    {
        NewClass(trial: true).Status.ShouldBe(ClassStatus.Trial);
        NewClass(trial: false).Status.ShouldBe(ClassStatus.Pending);
    }

    [Fact]
    public void Confirm_TrialToActive_RaisesActivatedEvent()
    {
        var c = NewClass();

        c.Confirm(Student, Now).IsSuccess.ShouldBeTrue();

        c.Status.ShouldBe(ClassStatus.Active);
        c.DomainEvents.Single().ShouldBeOfType<ClassActivatedDomainEvent>();
    }

    [Fact]
    public void OnlyStudent_CanConfirm()
    {
        NewClass().Confirm(Tutor, Now).Error.Code.ShouldBe("Class.OnlyStudent");
    }

    [Fact]
    public void State_RejectsInvalidTransitions()
    {
        var c = NewClass(trial: false);
        c.DeclineTrial(Student, null, Now).Error.Code.ShouldBe("Class.InvalidTransition"); // Pending không có học thử
        c.Complete(Tutor, Now).Error.Code.ShouldBe("Class.InvalidTransition");             // chưa Active

        c.Confirm(Student, Now);
        c.Confirm(Student, Now).Error.Code.ShouldBe("Class.InvalidTransition");             // Active rồi

        c.Cancel(Tutor, "Chuyển công tác", Now).IsSuccess.ShouldBeTrue();
        c.Cancel(Tutor, "lần 2", Now).Error.Code.ShouldBe("Class.InvalidTransition");       // đã huỷ
    }

    [Fact]
    public void DeclineTrial_CancelsClass_AndUpcomingSessions()
    {
        var c = NewClass();
        c.AddSessions(Tutor, [Slot(1)], null, Now);

        c.DeclineTrial(Student, "Không hợp", Now).IsSuccess.ShouldBeTrue();

        c.Status.ShouldBe(ClassStatus.Cancelled);
        c.Sessions.Single().Status.ShouldBe(SessionStatus.Cancelled);
        c.DomainEvents.OfType<ClassCancelledDomainEvent>().Single().WasActive.ShouldBeFalse();
    }

    [Fact]
    public void Trial_AllowsAtMostTwoSessions()
    {
        var c = NewClass();

        c.AddSessions(Tutor, [Slot(1), Slot(2)], null, Now).IsSuccess.ShouldBeTrue();
        c.AddSessions(Tutor, [Slot(3)], null, Now).Error.Code.ShouldBe("Schedule.TrialLimit");

        c.Confirm(Student, Now);
        c.AddSessions(Tutor, [Slot(3)], null, Now).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void AddSessions_RejectsOverlap_Past_AndBadLength()
    {
        var c = NewClass(trial: false);
        c.AddSessions(Tutor, [Slot(1)], null, Now);

        c.AddSessions(Tutor, [Slot(1, hour: 13)], null, Now).Error.Code.ShouldBe("Schedule.Overlap");
        c.AddSessions(Tutor, [Slot(-1)], null, Now).Error.Code.ShouldBe("Schedule.InPast");
        c.AddSessions(Tutor, [Slot(2, minutes: 15)], null, Now).Error.Code.ShouldBe("Schedule.InvalidLength");
        c.AddSessions(Student, [Slot(3)], null, Now).Error.Code.ShouldBe("Class.OnlyTutor");
    }

    [Fact]
    public void Makeup_OnlyForCancelledSession_AndOnlyOnce()
    {
        var c = NewClass(trial: false);
        c.AddSessions(Tutor, [Slot(1)], null, Now);
        var session = c.Sessions.Single();
        typeof(ClassSession).BaseType!.GetProperty("Id")!.SetValue(session, 7L);

        c.AddMakeupSession(Tutor, 7, Slot(2), Now).Error.Code.ShouldBe("Schedule.MakeupInvalid");

        c.CancelSession(Student, 7, "Ốm", Now).IsSuccess.ShouldBeTrue();
        var makeup = c.AddMakeupSession(Tutor, 7, Slot(2), Now);
        makeup.IsSuccess.ShouldBeTrue();
        makeup.Value.IsMakeup.ShouldBeTrue();
        c.AddMakeupSession(Tutor, 7, Slot(3), Now).Error.Code.ShouldBe("Schedule.MakeupExists");
    }

    [Fact]
    public void WeeklyFactory_GeneratesSessionsInUtc()
    {
        // Thứ 2, 30/11/2026; học thứ 3 + thứ 5 lúc 19:00 giờ VN trong 2 tuần
        var slots = ScheduleFactory.Weekly(new WeeklyPattern(
            new DateOnly(2026, 11, 30), [DayOfWeek.Tuesday, DayOfWeek.Thursday], "19:00", 90, Weeks: 2, TimeZoneOffsetMinutes: 420));

        slots.Count.ShouldBe(4);
        slots[0].Start.ShouldBe(new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc));
        slots[1].Start.ShouldBe(new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc));
        slots[3].Start.ShouldBe(new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc));
        slots.All(s => s.End - s.Start == TimeSpan.FromMinutes(90)).ShouldBeTrue();
    }
}
