namespace Wusool.Application.Catalog;
public sealed record PublicFacility(string Code,bool? Available);
public sealed record VisitorPlace(Guid Id,Guid OrganizationId,string Name,string BranchName,string OrganizationName,string? City,string? Address,string? Category,decimal? Latitude,decimal? Longitude,string? Description,decimal? Score,IReadOnlyList<PublicFacility> Facilities,IReadOnlyList<PublicService> Services);
public sealed record VisitorReview(Guid Id,Guid BranchId,string BranchName,string? City,string? Category,int Rating,string? Title,string Comment,DateTimeOffset CreatedAt,bool VerifiedVisit);
public interface IPublicDiscovery
{
 Task<CatalogPage<VisitorPlace>> PlacesAsync(string? search,int page,CancellationToken ct,Guid? id=null);
 Task<CatalogPage<VisitorReview>> ReviewsAsync(Guid? branch,int page,CancellationToken ct);
 Task<object> HoursAsync(Guid id,CancellationToken ct);
 Task<object> JobsAsync(int page,CancellationToken ct);
}
