using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Classroom.Domain;

internal enum ClassStatus
{
    /// <summary>Đã ghép, chờ học viên xác nhận học chính thức (không học thử).</summary>
    Pending,

    /// <summary>Đang học thử 1–2 buổi (FR-TRIAL-02).</summary>
    Trial,

    Active,
    Completed,
    Cancelled,
}

/// <summary>
/// State pattern: mỗi trạng thái của lớp là một object quyết định thao tác nào hợp lệ.
/// TutorClass chỉ uỷ quyền cho state hiện tại — không còn chuỗi if/switch rải rác khắp aggregate.
///
///   PENDING ──confirm──► ACTIVE ──complete──► COMPLETED
///   TRIAL ───confirm──► ACTIVE
///   TRIAL ───decline──► CANCELLED      (mọi trạng thái chưa kết thúc ──cancel──► CANCELLED)
/// </summary>
internal abstract class ClassState
{
    public abstract ClassStatus Status { get; }

    /// <summary>Có được thêm/sửa lịch học không.</summary>
    public virtual bool CanSchedule => false;

    /// <summary>Học viên xác nhận học chính thức (FR-TRIAL-03).</summary>
    public virtual Result<ClassStatus> Confirm() => Invalid("xác nhận học chính thức");

    /// <summary>Học viên không tiếp tục sau học thử (FR-TRIAL-03).</summary>
    public virtual Result<ClassStatus> DeclineTrial() => Invalid("từ chối sau học thử");

    public virtual Result<ClassStatus> Cancel() => Invalid("huỷ lớp");

    public virtual Result<ClassStatus> Complete() => Invalid("kết thúc lớp");

    protected Result<ClassStatus> Invalid(string action) =>
        Error.Conflict("Class.InvalidTransition", $"Không thể {action} khi lớp đang ở trạng thái {Status}.");

    public static ClassState For(ClassStatus status) => status switch
    {
        ClassStatus.Pending => PendingState.Instance,
        ClassStatus.Trial => TrialState.Instance,
        ClassStatus.Active => ActiveState.Instance,
        ClassStatus.Completed => CompletedState.Instance,
        ClassStatus.Cancelled => CancelledState.Instance,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}

internal sealed class PendingState : ClassState
{
    public static readonly PendingState Instance = new();

    public override ClassStatus Status => ClassStatus.Pending;

    public override bool CanSchedule => true;

    public override Result<ClassStatus> Confirm() => ClassStatus.Active;

    public override Result<ClassStatus> Cancel() => ClassStatus.Cancelled;
}

internal sealed class TrialState : ClassState
{
    public static readonly TrialState Instance = new();

    public override ClassStatus Status => ClassStatus.Trial;

    public override bool CanSchedule => true;

    public override Result<ClassStatus> Confirm() => ClassStatus.Active;

    public override Result<ClassStatus> DeclineTrial() => ClassStatus.Cancelled;

    public override Result<ClassStatus> Cancel() => ClassStatus.Cancelled;
}

internal sealed class ActiveState : ClassState
{
    public static readonly ActiveState Instance = new();

    public override ClassStatus Status => ClassStatus.Active;

    public override bool CanSchedule => true;

    public override Result<ClassStatus> Cancel() => ClassStatus.Cancelled;

    public override Result<ClassStatus> Complete() => ClassStatus.Completed;
}

internal sealed class CompletedState : ClassState
{
    public static readonly CompletedState Instance = new();

    public override ClassStatus Status => ClassStatus.Completed;
}

internal sealed class CancelledState : ClassState
{
    public static readonly CancelledState Instance = new();

    public override ClassStatus Status => ClassStatus.Cancelled;
}
