namespace Wusool.Application.Catalog;

public sealed record PortalOrganization(Guid Id,string Name,string? Type,string? Description,string? City,string? Address,double? Rating,int ReviewCount,string? Image=null,string? NameEn=null,string? NameAr=null,string? DescriptionEn=null,string? DescriptionAr=null,string? AddressEn=null,string? CityEn=null);
public sealed record PortalFacility(string Code,bool? Available,string? Notes,bool Verified=false);
public sealed record PortalBranch(Guid Id,Guid OrganizationId,string BranchName,string OrganizationName,string? City,string? Address,string? Description,decimal? Latitude,decimal? Longitude,string? Category,bool BookingEnabled,IReadOnlyList<PortalFacility> Facilities,double? Rating,int ReviewCount,decimal? AccessibilityScore=null,string? BranchNameEn=null,string? AddressEn=null,string? CityEn=null);
public sealed record PortalService(Guid Id,Guid BranchId,Guid OrganizationId,string Name,string Description,string? Category,string Instructions,int? DurationMinutes,bool Available,bool BookingEligible,string? UnbookableReason,string? SourceUrl,IReadOnlyList<string> RequiredDocuments,string? NameEn=null,string? DescriptionEn=null);
public sealed record PortalOrganizationService(Guid Id,Guid OrganizationId,string Name,string? Description,string? Category,string? NameEn=null,string? DescriptionEn=null);
public sealed record PortalCatalog(IReadOnlyList<PortalOrganization> Organizations,IReadOnlyList<PortalBranch> Branches,IReadOnlyList<PortalService> Services,IReadOnlyList<PortalOrganizationService> OrganizationServices);
public sealed record PortalFavorite(string Kind,Guid Id,Guid? BranchId=null);
public sealed record ReviewInput(Guid BookingId,int Rating,string? Title,string Comment,string? InformationAccuracy,string? Recommended,IReadOnlyList<string>? AccessibilityFeatures,Guid? PhotoMediaId=null);
public sealed record ReportInput(Guid? BranchId,Guid? BookingId,string Subject,string Description,string? IssueType,string? Severity,string? ObservedDate,Guid? PhotoMediaId=null);
public sealed record PlaceInput(string Name,string? Address,string? City,decimal? Latitude,decimal? Longitude,string? Description,string? PlaceType=null,string? AccessibilityNotes=null);
public sealed record JobApplyInput(bool Consent,Guid ProfileVersion,IReadOnlyList<JobAnswerInput> Answers);
public sealed record JobAnswerInput(Guid QuestionId,string Answer);
public interface IUserPortal
{
 Task<PortalCatalog> CatalogAsync(CancellationToken ct);
 Task<IReadOnlyList<PortalFavorite>> FavoritesAsync(string owner,CancellationToken ct);
 Task SetFavoriteAsync(string owner,string kind,Guid id,bool saved,CancellationToken ct);
 Task<object> ReviewsAsync(string owner,bool mine,CancellationToken ct,int page=1,int pageSize=100);
 Task<object> SaveReviewAsync(string owner,Guid? id,Guid? expected,ReviewInput input,CancellationToken ct);
 Task DeleteReviewAsync(string owner,Guid id,Guid expected,CancellationToken ct);
 Task<object> ReportsAsync(string owner,CancellationToken ct,int page=1,int pageSize=100);
 Task<object> CreateReportAsync(string owner,ReportInput input,CancellationToken ct);
 Task<object> EditReportAsync(string owner,Guid id,Guid expected,ReportInput input,CancellationToken ct);
 Task DeleteReportAsync(string owner,Guid id,Guid expected,CancellationToken ct);
 Task<object> SubmitPlaceAsync(string owner,PlaceInput input,CancellationToken ct);
 Task<object> JobsAsync(CancellationToken ct,int page=1,int pageSize=100);
 Task<object> ApplicationsAsync(string owner,CancellationToken ct,int page=1,int pageSize=100);
 Task<object> ApplyAsync(string owner,Guid vacancy,JobApplyInput input,CancellationToken ct);
 Task<object> RecruitmentRecordsAsync(string owner,string kind,CancellationToken ct);
 Task<object> RecruitmentActionAsync(string owner,string kind,Guid id,Guid expected,string action,IReadOnlyList<JobAnswerInput>? answers,CancellationToken ct);
}

