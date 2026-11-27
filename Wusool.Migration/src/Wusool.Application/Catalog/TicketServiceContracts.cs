namespace Wusool.Application.Catalog;

public sealed record ServiceHoursEdit(IReadOnlyDictionary<string,HoursDay>? WorkingHours,IReadOnlyList<HoursSpecial> SpecialHours,IReadOnlyList<string> ClosedDates);
public sealed record TicketServiceEdit(Guid? Id,string Name,string Description,string? Category,string Instructions,IReadOnlyList<string> RequiredDocuments,int? DurationMinutes,int? Capacity,int? BufferMinutes,bool Active,bool Available,bool IsPublished,string Status,string? SourceUrl,string VerificationStatus,DateTimeOffset? VerifiedAt,decimal? Fee,string? Currency)
{
 public string? NameEn {get;init;} public string? NameAr {get;init;} public string? DescriptionEn {get;init;} public string? DescriptionAr {get;init;}
 public ServiceHoursEdit? Hours {get;init;}
}
public sealed record TicketServiceData(Guid Id,Guid BranchId,Guid OrganizationId,string Name,string Description,string? Category,string Instructions,IReadOnlyList<string> RequiredDocuments,int? DurationMinutes,int? Capacity,int? BufferMinutes,bool Active,bool Available,bool IsPublished,string Status,string? SourceUrl,string VerificationStatus,DateTimeOffset? VerifiedAt,decimal? Fee,string? Currency,bool OperationalPolicyOfficial,Guid Version,bool BookingEligible,string? UnbookableReason)
{
 public string? NameEn {get;init;} public string? NameAr {get;init;} public string? DescriptionEn {get;init;} public string? DescriptionAr {get;init;}
 public ServiceHoursEdit? Hours {get;init;}
}
public sealed record TicketServiceList(IReadOnlyList<TicketServiceData> Items,Guid Version);
public sealed record BookingPolicy(bool BookingEnabled,int? Capacity,int? AssistanceCapacity,int? MinAdvanceMinutes,int? MaxAdvanceDays,int? PendingHoldMinutes);
public interface ITicketServices
{
    Task<TicketServiceList> ReadAsync(ManagementActor? actor,Guid branch,bool publishedOnly,CancellationToken ct);
    Task<TicketServiceList> SaveAsync(ManagementActor actor,Guid branch,Guid expected,IReadOnlyList<TicketServiceEdit> items,CancellationToken ct);
    Task<(BookingPolicy Policy,Guid Version)> PolicyAsync(ManagementActor actor,Guid branch,CancellationToken ct);
    Task<Guid> SavePolicyAsync(ManagementActor actor,Guid branch,Guid expected,BookingPolicy input,CancellationToken ct);
}
