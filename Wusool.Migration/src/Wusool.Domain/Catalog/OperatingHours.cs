namespace Wusool.Domain.Catalog;

public sealed class OperatingSchedule
{
    public Guid Id { get; set; }
    public Guid BranchId { get; set; }
    public string CreatedById { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public byte[] ContentHash { get; set; } = [];
    public ICollection<WeeklyHours> Week { get; set; } = [];
    public ICollection<SpecialHours> SpecialDays { get; set; } = [];
    public ICollection<ClosedDate> Closures { get; set; } = [];
}
public sealed class WeeklyHours
{
    public Guid ScheduleId { get; set; }
    public int Day { get; set; }
    public bool IsOpen { get; set; }
    public ICollection<OperatingPeriod> Periods { get; set; } = [];
}
public sealed class OperatingPeriod
{
    public Guid ScheduleId { get; set; }
    public int Day { get; set; }
    public int Position { get; set; }
    public int OpenMinute { get; set; }
    public int CloseMinute { get; set; }
}
public sealed class SpecialHours
{
    public Guid Id { get; set; }
    public Guid ScheduleId { get; set; }
    public DateOnly Date { get; set; }
    public bool IsClosed { get; set; }
    public string Note { get; set; } = "";
    public ICollection<SpecialOperatingPeriod> Periods { get; set; } = [];
}
public sealed class SpecialOperatingPeriod
{
    public Guid SpecialHoursId { get; set; }
    public int Position { get; set; }
    public int OpenMinute { get; set; }
    public int CloseMinute { get; set; }
}
public sealed class ClosedDate
{
    public Guid ScheduleId { get; set; }
    public DateOnly Date { get; set; }
}
public sealed class HoursChangeRequest
{
    public Guid Id { get; set; }
    public Guid BranchId { get; set; }
    public Guid ProposedScheduleId { get; set; }
    public Guid? BeforeScheduleId { get; set; }
    public long BaseHoursRevision { get; set; }
    public long Revision { get; set; }
    public Guid Version { get; set; }
    public string Status { get; set; } = "";
    public string RequestedById { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public string? Reason { get; set; }
    public string? ReviewedById { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewReason { get; set; }
}
