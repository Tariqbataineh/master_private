using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Profiles;
using Wusool.Domain.Communication;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Personalization;
using Wusool.Domain.Schema.Communication;

namespace Wusool.BalancedPreparation;

// Not registered with the application. These adapters prepare the same scoped storage
// operations; existing controllers, validation, public visibility and transactions stay in place.
public static class BalancedCompatibility
{
 public static string Actor(ClaimsPrincipal principal,string role)
 {
  if(principal.Identity?.IsAuthenticated!=true)throw new ResourceFailure(401,"UNAUTHENTICATED","Authentication required.");
  var id=principal.FindFirstValue(ClaimTypes.NameIdentifier);
  if(string.IsNullOrWhiteSpace(id)||!principal.IsInRole(role))throw new ResourceFailure(403,"FORBIDDEN","Required role unavailable.");
  return id;
 }
 public static void Page(int page,int size)
 {if(page<1||size is <1 or >100||page>(int.MaxValue/size))throw new ResourceFailure(400,"INVALID_PAGE","Use a bounded page of 1–100 records.");}
 public static void Expected(Guid actual,Guid? expected)
 {
  if(expected is null)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Version required.");
  if(actual!=expected)throw new ResourceFailure(412,"CONFLICT","Reload before changing this record.");
 }
 public static SavedItem From(OrganizationFavorite old,Guid storageId)=>Legacy(storageId,old.UserId,"organization",old.OrganizationId,old.Id,old.Version,old.CreatedAt,old.UpdatedAt);
 public static SavedItem From(ServiceFavorite old,Guid storageId)=>Legacy(storageId,old.UserId,"catalog-service",old.ServiceId,old.Id,old.Version,old.CreatedAt,old.UpdatedAt);
 public static SavedItem From(TicketServiceFavorite old,Guid storageId)=>Legacy(storageId,old.UserId,"service",old.TicketServiceId,old.Id,old.Version,old.CreatedAt,old.UpdatedAt);
 public static SavedItem From(UserSavedPlace old,Guid storageId,Guid version)
 {var row=Target(storageId,old.UserId,"branch",old.BranchId,version);row.MigratedFromLegacy=true;return row;}
 private static SavedItem Legacy(Guid id,string owner,string kind,Guid target,Guid legacyId,Guid legacyVersion,DateTimeOffset created,DateTimeOffset updated)
 {
  if(legacyId==Guid.Empty||legacyVersion==Guid.Empty||created==default||updated==default)throw new InvalidOperationException("Incomplete historical metadata; reconciliation required.");
  var row=Target(id,owner,kind,target,legacyVersion);row.MigratedFromLegacy=true;row.LegacyId=legacyId;row.LegacyVersion=legacyVersion;row.CreatedAt=created;row.UpdatedAt=updated;return row;
 }
 public static SavedItem Native(ClaimsPrincipal principal,string kind,Guid target,DateTimeOffset now)
 {
  if(now==default)throw new ArgumentException("Actual creation time required.");
  var row=Target(Guid.NewGuid(),Actor(principal,"User"),kind,target,Guid.NewGuid());row.CreatedAt=row.UpdatedAt=now;return row;
 }
 private static SavedItem Target(Guid id,string owner,string kind,Guid target,Guid version)
 {
  if(id==Guid.Empty||target==Guid.Empty||version==Guid.Empty||string.IsNullOrWhiteSpace(owner)||owner.Length>450)throw new ArgumentException("Valid storage/owner/target/version required.");
  var row=new SavedItem{Id=id,UserId=owner,Kind=kind,Version=version};
  switch(kind){case "organization":row.OrganizationId=target;break;case "catalog-service":row.CatalogServiceId=target;break;case "service":row.TicketServiceId=target;break;case "branch":row.BranchId=target;break;default:throw new ArgumentException("Unknown saved-item kind.");}
  return row;
 }
 // Both source tables can use the same Guid. SourceKind remains part of the persistent key.
 public static PersonalNotification From(UserNotification old)=>new(){SourceKind="user",Id=old.Id,RecipientUserId=old.OwnerId,Title=old.Title,Message=old.Message,ReadAt=old.ReadAt,BookingReference=old.BookingReference,Version=old.Version,CreatedAt=old.CreatedAt};
 public static PersonalNotification From(AdminNotification old)=>new(){SourceKind="admin",Id=old.Id,RecipientUserId=old.RecipientId,Title=old.Title,Message=old.Message,ReadAt=old.ReadAt,ResourceType=old.ResourceType,ResourceReference=old.ResourceReference,Version=old.Version,CreatedAt=old.CreatedAt,UpdatedAt=old.UpdatedAt};
 public static void MarkRead(PersonalNotification row,ClaimsPrincipal principal,Guid? expected,DateTimeOffset now)
 {
  var role=row.SourceKind switch{"user"=>"User","admin"=>"Admin",_=>throw new ArgumentException("Unknown notification scope.")};
  if(row.RecipientUserId!=Actor(principal,role))throw new ResourceFailure(404,"NOT_FOUND","Notification unavailable.");
  Expected(row.Version,expected);
  if(now==default)throw new ArgumentException("Actual update time required.");
  if(row.ReadAt is not null)return;
  row.ReadAt=now;row.Version=Guid.NewGuid();if(row.SourceKind=="admin")row.UpdatedAt=now;
 }
}

public sealed record SavedItemRow(Guid Id,string Kind,Guid TargetId,Guid Version,DateTimeOffset? CreatedAt);
public sealed record NotificationRow(Guid Id,string Title,string Message,DateTimeOffset? ReadAt,DateTimeOffset CreatedAt,Guid Version,string? BookingReference,string? ResourceType,string? ResourceReference);
public sealed record CareerRow(bool Present,string? City,string? EducationLevel,string? University,string? Major,string? GraduationYear,string? Gpa,string? EmploymentStatus,string? YearsExperience,string? Skills,string? LinkedinUrl,string? PortfolioUrl,string? ProfessionalSummary);
public sealed record ProfileRow(string Name,string ContactPhone,Guid Version,CareerRow Career);

public sealed class BalancedReadAdapter(BalancedPreparationDbContext db)
{
 public IQueryable<SavedItemRow> Saved(ClaimsPrincipal principal,string kind,int page=1,int size=100)
 {
  var owner=BalancedCompatibility.Actor(principal,"User");BalancedCompatibility.Page(page,size);
  if(kind is not ("organization" or "catalog-service" or "service" or "branch"))throw new ArgumentException("Unknown saved-item kind.");
  return db.Set<SavedItem>().AsNoTracking().Where(x=>x.UserId==owner&&x.Kind==kind).OrderBy(x=>x.Id).Skip((page-1)*size).Take(size).Select(x=>new SavedItemRow(x.LegacyId??x.Id,x.Kind,x.TargetId,x.Version,x.CreatedAt));
 }
 public IQueryable<NotificationRow> Notifications(ClaimsPrincipal principal,string source,int page=1,int size=100)
 {
  var role=source switch{"user"=>"User","admin"=>"Admin",_=>throw new ArgumentException("Unknown source.")};
  var owner=BalancedCompatibility.Actor(principal,role);BalancedCompatibility.Page(page,size);
  return db.Set<PersonalNotification>().AsNoTracking().Where(x=>x.RecipientUserId==owner&&x.SourceKind==source).OrderByDescending(x=>x.CreatedAt).ThenBy(x=>x.Id).Skip((page-1)*size).Take(size).Select(x=>new NotificationRow(x.Id,x.Title,x.Message,x.ReadAt,x.CreatedAt,x.Version,x.BookingReference,x.ResourceType,x.ResourceReference));
 }
 public IQueryable<ProfileRow> Profile(ClaimsPrincipal principal)
 {
  var owner=BalancedCompatibility.Actor(principal,"User");
  return db.Set<UserProfile>().AsNoTracking().Where(x=>x.UserId==owner).Select(x=>new ProfileRow(x.Name,x.ContactPhone,x.Version,new CareerRow(x.CareerPresent,x.CareerCity,x.CareerEducationLevel,x.CareerUniversity,x.CareerMajor,x.CareerGraduationYear,x.CareerGpa,x.CareerEmploymentStatus,x.CareerYearsExperience,x.CareerSkills,x.CareerLinkedinUrl,x.CareerPortfolioUrl,x.CareerProfessionalSummary)));
 }
 // Keep canonical approved schedules. Never translate the legacy hour tables into
 // availability or silently choose a different schedule. Caller supplies server-authorized scope.
 internal IQueryable<OperatingSchedule> ScheduleGraph(Guid authorizedBranch,Guid approvedSchedule)
  =>db.Set<OperatingSchedule>().AsNoTracking().Where(x=>x.Id==approvedSchedule&&x.BranchId==authorizedBranch)
   .Include(x=>x.Week).ThenInclude(x=>x.Periods)
   .Include(x=>x.SpecialDays).ThenInclude(x=>x.Periods)
   .Include(x=>x.Closures).AsSplitQuery();
}
