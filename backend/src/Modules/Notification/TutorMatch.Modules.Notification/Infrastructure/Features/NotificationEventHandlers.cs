using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Modules.Billing.Contracts;
using TutorMatch.Modules.Chat.Contracts;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Matching.Contracts;
using TutorMatch.Modules.Moderation.Contracts;
using TutorMatch.Modules.Notification.Contracts;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.Modules.Reviews.Contracts;
using TutorMatch.Modules.Support.Contracts;

namespace TutorMatch.Modules.Notification.Infrastructure.Features;

/// <summary>
/// Observer: Notification lắng nghe sự kiện của mọi module khác và chuyển thành thông báo cho đúng người
/// (FR-NOTI-04: nghỉ học, học bù, học phí, tin nhắn mới...). Các module phát sự kiện không hề biết Notification tồn tại.
/// </summary>
internal sealed class NotificationEventHandlers(NotificationDispatcher dispatcher, IProfilesModuleApi profiles) :
    IIntegrationEventHandler<ApplicationSubmittedIntegrationEvent>,
    IIntegrationEventHandler<PostMatchedIntegrationEvent>,
    IIntegrationEventHandler<ClassRequestCreatedIntegrationEvent>,
    IIntegrationEventHandler<ClassRequestRespondedIntegrationEvent>,
    IIntegrationEventHandler<ClassOpenedIntegrationEvent>,
    IIntegrationEventHandler<ClassActivatedIntegrationEvent>,
    IIntegrationEventHandler<ClassCancelledIntegrationEvent>,
    IIntegrationEventHandler<SessionChangedIntegrationEvent>,
    IIntegrationEventHandler<SessionReminderDueIntegrationEvent>,
    IIntegrationEventHandler<TutorKycApprovedIntegrationEvent>,
    IIntegrationEventHandler<TutorKycRejectedIntegrationEvent>,
    IIntegrationEventHandler<TuitionReminderIntegrationEvent>,
    IIntegrationEventHandler<TuitionConfirmedIntegrationEvent>,
    IIntegrationEventHandler<CommissionCreatedIntegrationEvent>,
    IIntegrationEventHandler<CommissionReminderIntegrationEvent>,
    IIntegrationEventHandler<CommissionPaidIntegrationEvent>,
    IIntegrationEventHandler<ReviewPublishedIntegrationEvent>,
    IIntegrationEventHandler<MessageSentIntegrationEvent>,
    IIntegrationEventHandler<TicketUpdatedIntegrationEvent>,
    IIntegrationEventHandler<ModerationDecidedIntegrationEvent>
{
    private Task Send(long userId, string title, string content, string type, string link, long? sender = null, CancellationToken ct = default) =>
        dispatcher.SendAsync(new NotificationRequest([userId], title, content, type, link, sender), null, ct);

    private async Task<string> NameAsync(long userId, CancellationToken ct) =>
        (await profiles.GetUserAsync(userId, ct))?.FullName ?? "Người dùng";

    private static readonly System.Globalization.CultureInfo Vi = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");

    private static string Money(decimal amount) => amount.ToString("N0", Vi) + "đ";

    // ---------------- Matching ----------------
    public async Task Handle(ApplicationSubmittedIntegrationEvent e, CancellationToken ct) =>
        await Send(e.StudentUserId, "Có gia sư ứng tuyển", $"{await NameAsync(e.TutorUserId, ct)} vừa ứng tuyển bài \"{e.PostTitle}\".",
            NotificationTypes.Class, "posts", e.TutorUserId, ct);

    public async Task Handle(PostMatchedIntegrationEvent e, CancellationToken ct)
    {
        await Send(e.AcceptedTutorUserId, "Bạn đã được chọn!", $"Học viên đã chọn bạn cho bài \"{e.PostTitle}\". Lớp học đã được tạo.",
            NotificationTypes.Class, "classes", e.StudentUserId, ct);
        // BR-02: thông báo từ chối tự động cho các gia sư còn lại.
        if (e.RejectedTutorUserIds.Count > 0)
            await dispatcher.SendAsync(new NotificationRequest(e.RejectedTutorUserIds, "Bài đăng đã có gia sư",
                $"Học viên đã chọn gia sư khác cho bài \"{e.PostTitle}\". Cảm ơn bạn đã ứng tuyển!", NotificationTypes.Class, "tutor-board"), null, ct);
    }

    public async Task Handle(ClassRequestCreatedIntegrationEvent e, CancellationToken ct) =>
        await Send(e.TutorUserId, "Yêu cầu đặt lịch mới",
            $"{await NameAsync(e.StudentUserId, ct)} muốn {(e.IsTrial ? "học thử" : "đặt lịch học")} với bạn.",
            NotificationTypes.Class, "tutor-board", e.StudentUserId, ct);

    public async Task Handle(ClassRequestRespondedIntegrationEvent e, CancellationToken ct) =>
        await Send(e.StudentUserId, e.Accepted ? "Gia sư đã nhận lớp" : "Gia sư từ chối yêu cầu",
            e.Accepted
                ? $"{await NameAsync(e.TutorUserId, ct)} đã chấp nhận yêu cầu của bạn. Xem lớp học để bắt đầu."
                : $"{await NameAsync(e.TutorUserId, ct)} chưa thể nhận lớp.{(string.IsNullOrWhiteSpace(e.Reason) ? "" : $" Lý do: {e.Reason}")}",
            NotificationTypes.Class, e.Accepted ? "classes" : "home", e.TutorUserId, ct);

    // ---------------- Classroom ----------------
    public async Task Handle(ClassOpenedIntegrationEvent e, CancellationToken ct)
    {
        var text = e.IsTrial ? "Lớp học thử đã được tạo. Gia sư sẽ xếp lịch buổi học thử." : "Lớp học đã được tạo, chờ học viên xác nhận học chính thức.";
        await dispatcher.SendAsync(new NotificationRequest([e.TutorUserId, e.StudentUserId], "Lớp học mới", text, NotificationTypes.Class, "classes"), null, ct);
    }

    public async Task Handle(ClassActivatedIntegrationEvent e, CancellationToken ct) =>
        await Send(e.TutorUserId, "Học viên xác nhận học chính thức",
            $"{await NameAsync(e.StudentUserId, ct)} đã xác nhận học chính thức. Hãy chọn ngày thu học phí trong mục Học phí.",
            NotificationTypes.Class, "tuition", e.StudentUserId, ct);

    public async Task Handle(ClassCancelledIntegrationEvent e, CancellationToken ct)
    {
        var other = e.CancelledByUserId == e.TutorUserId ? e.StudentUserId : e.TutorUserId;
        await Send(other, "Lớp học đã bị huỷ", $"{await NameAsync(e.CancelledByUserId, ct)} đã huỷ lớp. Lý do: {e.Reason}",
            NotificationTypes.Class, "classes", e.CancelledByUserId, ct);
    }

    public async Task Handle(SessionChangedIntegrationEvent e, CancellationToken ct)
    {
        var recipient = e.ChangedByUserId == e.TutorUserId ? e.StudentUserId : e.TutorUserId;
        var when = e.StartTime.AddHours(7).ToString("HH:mm dd/MM");
        var (title, text) = e.ChangeType switch
        {
            SessionChangeTypes.Cancelled => ("Thông báo nghỉ học", $"Buổi học lúc {when} đã được báo nghỉ."),
            SessionChangeTypes.Rescheduled => ("Đổi lịch học", $"Buổi học được dời sang {when}."),
            SessionChangeTypes.Makeup => ("Lịch học bù", $"Gia sư đã xếp buổi học bù lúc {when}."),
            _ => ("Lịch học mới", $"Gia sư đã xếp lịch học, buổi gần nhất lúc {when}."),
        };
        await Send(recipient, title, text, NotificationTypes.Schedule, "classes", e.ChangedByUserId, ct);
    }

    public async Task Handle(SessionReminderDueIntegrationEvent e, CancellationToken ct)
    {
        var when = e.StartTime.AddHours(7).ToString("HH:mm dd/MM");
        var title = e.ReminderType == ReminderTypes.OneDay ? "Nhắc lịch học ngày mai" : "Sắp đến giờ học (30 phút)";
        await dispatcher.SendAsync(new NotificationRequest([e.TutorUserId, e.StudentUserId], title, $"Buổi học bắt đầu lúc {when}.",
            NotificationTypes.Schedule, "classes"), null, ct);
    }

    // ---------------- Profiles (KYC) ----------------
    public Task Handle(TutorKycApprovedIntegrationEvent e, CancellationToken ct) =>
        Send(e.TutorUserId, "Hồ sơ KYC đã được duyệt", "Bạn đã có tích xanh xác thực và có thể nhận lớp.", NotificationTypes.Kyc, "profile", null, ct);

    public Task Handle(TutorKycRejectedIntegrationEvent e, CancellationToken ct) =>
        Send(e.TutorUserId, "Hồ sơ KYC bị từ chối", $"Lý do: {e.Reason}. Vui lòng tải lại giấy tờ.", NotificationTypes.Kyc, "profile", null, ct);

    // ---------------- Billing ----------------
    public Task Handle(TuitionReminderIntegrationEvent e, CancellationToken ct)
    {
        var title = e.Stage switch
        {
            ReminderStages.Overdue => "Học phí đã quá hạn",
            ReminderStages.DueToday => "Hôm nay là hạn đóng học phí",
            _ => "Sắp đến hạn đóng học phí",
        };
        return Send(e.StudentUserId, title, $"Kỳ học phí {Money(e.Amount)}, hạn {e.DueDate:dd/MM/yyyy}.", NotificationTypes.Payment, "tuition", null, ct);
    }

    public async Task Handle(TuitionConfirmedIntegrationEvent e, CancellationToken ct)
    {
        if (e.ByTutor)
            await Send(e.StudentUserId, "Gia sư đã xác nhận nhận học phí", $"Khoản {Money(e.Amount)} đã được ghi nhận.", NotificationTypes.Payment, "tuition", e.TutorUserId, ct);
        else
            await Send(e.TutorUserId, "Học viên báo đã đóng học phí",
                $"{await NameAsync(e.StudentUserId, ct)} báo đã chuyển {Money(e.Amount)}. Vui lòng kiểm tra và xác nhận.", NotificationTypes.Payment, "tuition", e.StudentUserId, ct);
    }

    public Task Handle(CommissionCreatedIntegrationEvent e, CancellationToken ct) =>
        Send(e.TutorUserId, "Phát sinh phí hoa hồng", $"Hoa hồng tháng đầu {Money(e.Amount)}, hạn thanh toán {e.DueDate:dd/MM/yyyy}.",
            NotificationTypes.Commission, "tuition", null, ct);

    public Task Handle(CommissionReminderIntegrationEvent e, CancellationToken ct)
    {
        var title = e.Stage switch
        {
            ReminderStages.Overdue => "Hoa hồng quá hạn thanh toán",
            ReminderStages.DueToday => "Hôm nay là hạn thanh toán hoa hồng",
            _ => "Sắp đến hạn thanh toán hoa hồng",
        };
        return Send(e.TutorUserId, title, $"Khoản hoa hồng {Money(e.Amount)}, hạn {e.DueDate:dd/MM/yyyy}.", NotificationTypes.Commission, "tuition", null, ct);
    }

    public Task Handle(CommissionPaidIntegrationEvent e, CancellationToken ct) =>
        Send(e.TutorUserId, "Đã xác nhận thanh toán hoa hồng", $"Trung tâm đã nhận {Money(e.Amount)}. Cảm ơn bạn!", NotificationTypes.Commission, "tuition", null, ct);

    // ---------------- Reviews / Chat / Support / Moderation ----------------
    public Task Handle(ReviewPublishedIntegrationEvent e, CancellationToken ct) =>
        Send(e.TutorUserId, "Bạn có đánh giá mới", $"Một học viên vừa đánh giá bạn {e.Rating:0.#}/5 sao.", NotificationTypes.Review, "reviews", null, ct);

    public async Task Handle(MessageSentIntegrationEvent e, CancellationToken ct)
    {
        if (e.RecipientOnline) return; // đang online thì đã thấy tin nhắn realtime trong khung chat
        await Send(e.RecipientUserId, $"Tin nhắn mới từ {await NameAsync(e.SenderUserId, ct)}", e.Preview, NotificationTypes.Chat, "chats", e.SenderUserId, ct);
    }

    public Task Handle(TicketUpdatedIntegrationEvent e, CancellationToken ct) =>
        Send(e.OwnerUserId, $"Cập nhật yêu cầu hỗ trợ #{e.TicketId}",
            e.AdminMessage is { Length: > 0 } msg ? $"Quản trị viên phản hồi: {msg}" : $"Yêu cầu \"{e.Title}\" chuyển sang trạng thái {e.Status}.",
            NotificationTypes.Ticket, "support", null, ct);

    public Task Handle(ModerationDecidedIntegrationEvent e, CancellationToken ct)
    {
        var (title, text) = (e.TargetType, e.Approved) switch
        {
            (ModerationTargets.Post, true) => ("Bài đăng đã được duyệt", "Bài đăng của bạn đã hiển thị công khai."),
            (ModerationTargets.Post, false) => ("Bài đăng bị từ chối", $"Lý do: {e.Note ?? "vi phạm quy định nội dung"}."),
            (ModerationTargets.Review, false) => ("Đánh giá bị ẩn", $"Đánh giá của bạn vi phạm quy định: {e.Note ?? "nội dung không phù hợp"}."),
            (ModerationTargets.Review, true) => ("Đánh giá đã được duyệt", "Đánh giá của bạn đã hiển thị."),
            (ModerationTargets.Bio, false) => ("Phần giới thiệu bị gỡ", "Phần giới thiệu chứa thông tin liên hệ trái quy định đã bị xoá."),
            _ => (null, null),
        };
        return title is null ? Task.CompletedTask : Send(e.AuthorUserId, title, text!, NotificationTypes.System, "profile", null, ct);
    }
}
