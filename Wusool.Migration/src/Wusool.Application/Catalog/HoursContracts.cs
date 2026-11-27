namespace Wusool.Application.Catalog;

public sealed record HoursPeriod(string OpenTime,string CloseTime);
public sealed record HoursDay(bool IsOpen,string OpenTime,string CloseTime,IReadOnlyList<HoursPeriod>? Periods);
public sealed record HoursSpecial(string Date,string Status,string OpenTime,string CloseTime,IReadOnlyList<HoursPeriod>? Periods,string Note);
public sealed record HoursInput(IReadOnlyDictionary<string,HoursDay> WorkingHours,IReadOnlyList<HoursSpecial> SpecialHours,IReadOnlyList<string> ClosedDates);
public sealed record HoursPending(Guid Id,string Status,long Revision,Guid Version,HoursInput Proposed,string? Reason);
public sealed record HoursView(Guid BranchId,long HoursRevision,bool HasSchedule,HoursInput Schedule,HoursPending? Pending,Guid Version);
public sealed record HoursSaved(HoursView View,string Status,bool Applied);
public interface IBranchHours
{
    Task<HoursView> GetAsync(ManagementActor actor,Guid branch,CancellationToken ct);
    Task<HoursSaved> SaveAsync(ManagementActor actor,Guid branch,Guid expected,long hoursRevision,long? pendingRevision,HoursInput input,string? reason,CancellationToken ct);
    Task<HoursPending> ReviewAsync(ManagementActor actor,Guid request,Guid expected,string decision,string reason,CancellationToken ct);
}
