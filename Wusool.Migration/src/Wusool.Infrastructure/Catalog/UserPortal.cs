using System.Data;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Bookings;
using Wusool.Domain.Profiles;
using Wusool.Domain.Schema.Personalization;
using Wusool.Domain.Schema.Reviews;
using Wusool.Domain.Schema.Recruitment;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed partial class UserPortal(WusoolDbContext db,IUserMedia? media=null,Wusool.Application.Bookings.IBookings? bookingWorkflow=null):IUserPortal
{
 static ResourceFailure Invalid(string detail)=>new(400,"VALIDATION_ERROR",detail);
 static void Page(int page,int pageSize){if(page<1||page>100000||pageSize<1||pageSize>100)throw Invalid("Invalid pagination.");}
 static ResourceFailure Missing()=>new(404,"NOT_FOUND","The resource is unavailable to this account.");
 static void Text(string? value,int max,bool required=false){if(value?.Length>max||required&&string.IsNullOrWhiteSpace(value))throw Invalid("Required text is missing or exceeds its permitted length.");}
 public async Task<PortalCatalog> CatalogAsync(CancellationToken ct)
 {
  var visible=CatalogReader.Published(db);var ids=visible.Select(b=>b.Id);var orgs=visible.Select(b=>b.OrganizationId);
  var organizations=await db.Set<Organization>().AsNoTracking().Where(o=>orgs.Contains(o.Id)).OrderBy(o=>o.Name).Select(o=>new PortalOrganization(o.Id,o.Name,o.Type,o.PublicDescription,o.City,o.Address,
   db.VisitReviews.Where(r=>!r.IsDeleted&&r.State=="Visible"&&visible.Any(b=>b.Id==r.BranchId&&b.OrganizationId==o.Id)).Average(r=>(double?)r.Rating),db.VisitReviews.Count(r=>!r.IsDeleted&&r.State=="Visible"&&visible.Any(b=>b.Id==r.BranchId&&b.OrganizationId==o.Id)),
   // Newest approved (public) photo: organization-level first, then one of its published branches. Same rules as /api/catalog-images/public.
   db.MediaAssets.Where(m=>m.AvailabilityState=="catalog-image-public"&&m.CatalogOrganizationId==o.Id&&m.CatalogServiceId==null&&m.CatalogTicketServiceId==null&&m.CatalogDeclaredPosition==null&&(m.CatalogBranchId==null||visible.Any(b=>b.Id==m.CatalogBranchId)))
    .OrderBy(m=>m.CatalogBranchId==null?0:1).ThenByDescending(m=>m.CreatedAt).ThenBy(m=>m.Id).Select(m=>"/api/catalog-images/public/"+m.Id).FirstOrDefault())).ToListAsync(ct);
  // English/Arabic display names (LocalizedTexts via the compatibility view); the base Name stays the fallback.
  var organizationIds=organizations.Select(o=>o.Id).ToArray();
  var translations=(await db.OrganizationTranslations.AsNoTracking().Where(t=>organizationIds.Contains(t.OrganizationId)&&(t.Language=="en"||t.Language=="ar")).Select(t=>new{t.OrganizationId,t.Language,t.Name,t.Description}).ToListAsync(ct))
   .ToDictionary(t=>(t.OrganizationId,t.Language));
  organizations=organizations.Select(o=>{translations.TryGetValue((o.Id,"en"),out var en);translations.TryGetValue((o.Id,"ar"),out var ar);
   return o with{NameEn=en?.Name,NameAr=ar?.Name,DescriptionEn=en?.Description,DescriptionAr=ar?.Description};}).ToList();
  var branches=await visible.OrderBy(b=>b.Name).Select(b=>new PortalBranch(b.Id,b.OrganizationId,b.Name,b.Organization.Name,b.City,b.Address,b.Description,b.Latitude,b.Longitude,b.Organization.Type,b.BookingEnabled,
   db.BranchFacilities.Where(f=>f.BranchId==b.Id).OrderBy(f=>f.FeatureId).Select(f=>new PortalFacility(db.AccessibilityFeatures.Where(a=>a.Id==f.FeatureId).Select(a=>a.Code).Single(),f.Available,f.Notes,f.VerifiedAt!=null&&f.VerifiedById!=null)).ToList(),db.VisitReviews.Where(r=>r.BranchId==b.Id&&!r.IsDeleted&&r.State=="Visible").Average(r=>(double?)r.Rating),db.VisitReviews.Count(r=>r.BranchId==b.Id&&!r.IsDeleted&&r.State=="Visible"),db.Set<Wusool.Domain.Schema.Catalog.BranchAccessibilityAssessment>().Where(a=>a.BranchId==b.Id&&!a.IsDemo&&a.VerifiedAt!=null&&a.VerifiedById!=null&&a.Score>=0&&a.Score<=100).OrderByDescending(a=>a.VerifiedAt).ThenBy(a=>a.Id).Select(a=>a.Score).FirstOrDefault())).ToListAsync(ct);
  var services=await db.Set<TicketService>().AsNoTracking().Where(s=>ids.Contains(s.BranchId)&&!s.IsRemoved&&s.Active&&s.IsPublished&&s.Status=="published").OrderBy(s=>s.Name).Select(s=>new PortalService(s.Id,s.BranchId,s.OrganizationId,s.Name,s.Description,s.Category,s.Instructions,s.DurationMinutes,s.Available,
   s.Available&&s.ConfiguredById!=null&&s.DurationMinutes!=null&&s.Capacity!=null&&s.BufferMinutes!=null&&db.Set<Branch>().Any(b=>b.Id==s.BranchId&&b.BookingEnabled&&b.OperatingScheduleId!=null),
   s.ConfiguredById==null?"HISTORICAL_CONFIGURATION_UNVERIFIED":!s.Available?"SERVICE_UNAVAILABLE":!db.Set<Branch>().Any(b=>b.Id==s.BranchId&&b.BookingEnabled&&b.OperatingScheduleId!=null)?"BRANCH_BOOKING_DISABLED":null,s.SourceUrl,s.RequiredDocuments.OrderBy(d=>d.Position).Select(d=>d.Name).ToList())).ToListAsync(ct);
  var organizationServices=await db.Set<CatalogService>().AsNoTracking().Where(s=>s.Active&&orgs.Contains(s.OrganizationId)).OrderBy(s=>s.Name).Select(s=>new PortalOrganizationService(s.Id,s.OrganizationId,s.Name,s.Description,s.Category)).ToListAsync(ct);
  // English display text from the translation records (base Name/Description stay the Arabic originals).
  var branchIds=branches.Select(b=>b.Id).ToArray();
  var branchEn=await db.BranchTranslations.AsNoTracking().Where(t=>t.Language=="en"&&branchIds.Contains(t.BranchId)).Select(t=>new{t.BranchId,t.Name}).ToDictionaryAsync(t=>t.BranchId,t=>t.Name,ct);
  var serviceIds=services.Select(s=>s.Id).ToArray();
  var serviceEn=await db.TicketServiceTranslations.AsNoTracking().Where(t=>t.Language=="en"&&serviceIds.Contains(t.TicketServiceId)).Select(t=>new{t.TicketServiceId,t.Name,t.Description}).ToDictionaryAsync(t=>t.TicketServiceId,ct);
  var catalogIds=organizationServices.Select(s=>s.Id).ToArray();
  var catalogEn=await db.ServiceTranslations.AsNoTracking().Where(t=>t.Language=="en"&&catalogIds.Contains(t.ServiceId)).Select(t=>new{t.ServiceId,t.Name,t.Description}).ToDictionaryAsync(t=>t.ServiceId,ct);
  var branchPlaces=await LocalizedPlaces.EnglishAsync(db,"branch",ct);
  var orgPlaces=await LocalizedPlaces.EnglishAsync(db,"organization",ct);
  branches=branches.Select(b=>b with{BranchNameEn=branchEn.GetValueOrDefault(b.Id),AddressEn=branchPlaces.GetValueOrDefault(b.Id)?.Address,CityEn=branchPlaces.GetValueOrDefault(b.Id)?.City}).ToList();
  organizations=organizations.Select(o=>orgPlaces.TryGetValue(o.Id,out var place)?o with{AddressEn=place.Address,CityEn=place.City}:o).ToList();
  services=services.Select(s=>serviceEn.TryGetValue(s.Id,out var t)?s with{NameEn=t.Name,DescriptionEn=t.Description}:s).ToList();
  organizationServices=organizationServices.Select(s=>catalogEn.TryGetValue(s.Id,out var t)?s with{NameEn=t.Name,DescriptionEn=t.Description}:s).ToList();
  return new(organizations,branches,services,organizationServices);
 }
 public async Task<IReadOnlyList<PortalFavorite>> FavoritesAsync(string owner,CancellationToken ct)
 {
  // UNION ALL retains kinds/duplicates and owner predicates while avoiding four
  // round trips. Project DTOs after the set operation so EF keeps it in SQL.
  var organizations=db.OrganizationFavorites.AsNoTracking().Where(x=>x.UserId==owner).Select(x=>new {Kind="organization",Id=x.OrganizationId,BranchId=(Guid?)null});
  var tickets=db.TicketServiceFavorites.AsNoTracking().Where(x=>x.UserId==owner).Select(x=>new {Kind="service",Id=x.TicketServiceId,BranchId=db.Set<TicketService>().Where(s=>s.Id==x.TicketServiceId).Select(s=>(Guid?)s.BranchId).Single()});
  var catalog=db.ServiceFavorites.AsNoTracking().Where(x=>x.UserId==owner).Select(x=>new {Kind="catalog-service",Id=x.ServiceId,BranchId=(Guid?)null});
  var places=db.Set<UserSavedPlace>().AsNoTracking().Where(x=>x.UserId==owner).Select(x=>new {Kind="branch",Id=x.BranchId,BranchId=(Guid?)x.BranchId});
  return await organizations.Concat(tickets).Concat(catalog).Concat(places).Select(x=>new PortalFavorite(x.Kind,x.Id,x.BranchId)).ToListAsync(ct);
 }
 public async Task SetFavoriteAsync(string owner,string kind,Guid id,bool saved,CancellationToken ct)
 {
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var visible=CatalogReader.Published(db);
  if(kind=="organization")
  {
   var old=await db.OrganizationFavorites.SingleOrDefaultAsync(x=>x.UserId==owner&&x.OrganizationId==id,ct);
   if(saved&&!await visible.AnyAsync(b=>b.OrganizationId==id,ct))throw Missing();
   if(saved&&old is null)db.OrganizationFavorites.Add(new(){UserId=owner,OrganizationId=id});else if(!saved&&old is not null)db.Remove(old);
  }
  else if(kind=="service")
  {
   var old=await db.TicketServiceFavorites.SingleOrDefaultAsync(x=>x.UserId==owner&&x.TicketServiceId==id,ct);
   if(saved&&!await db.Set<TicketService>().AnyAsync(s=>s.Id==id&&s.Active&&s.IsPublished&&!s.IsRemoved&&s.Status=="published"&&visible.Any(b=>b.Id==s.BranchId),ct))throw Missing();
   if(saved&&old is null)db.TicketServiceFavorites.Add(new(){UserId=owner,TicketServiceId=id});else if(!saved&&old is not null)db.Remove(old);
  }
  else if(kind=="catalog-service")
  {
   var old=await db.ServiceFavorites.SingleOrDefaultAsync(x=>x.UserId==owner&&x.ServiceId==id,ct);
   if(saved&&!await db.Set<CatalogService>().AnyAsync(s=>s.Id==id&&s.Active&&visible.Any(b=>b.OrganizationId==s.OrganizationId),ct))throw Missing();
   if(saved&&old is null)db.ServiceFavorites.Add(new(){UserId=owner,ServiceId=id});else if(!saved&&old is not null)db.Remove(old);
  }
  else if(kind=="branch")
  {
   var old=await db.Set<UserSavedPlace>().SingleOrDefaultAsync(x=>x.UserId==owner&&x.BranchId==id,ct);
   if(saved&&!await visible.AnyAsync(b=>b.Id==id,ct))throw Missing();
   if(saved&&old is null)db.Add(new UserSavedPlace{UserId=owner,BranchId=id});else if(!saved&&old is not null)db.Remove(old);
  }
  else throw Invalid("Unknown favorite resource type.");
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
 }
 public async Task<object> ReviewsAsync(string owner,bool mine,CancellationToken ct,int page=1,int pageSize=100)
 {
  Page(page,pageSize);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var ids=CatalogReader.Published(db).Select(b=>b.Id);
  var query=db.VisitReviews.AsNoTracking().Where(r=>!r.IsDeleted&&(mine?r.UserId==owner:r.State=="Visible"&&ids.Contains(r.BranchId)));var total=await query.CountAsync(ct);
  var rows=await query.OrderByDescending(r=>r.CreatedAt).ThenBy(r=>r.Id).Skip((page-1)*pageSize).Take(pageSize).Select(r=>new{r.Id,r.UserId,r.BranchId,visitId=r.BookingId,r.Rating,r.Title,r.Comment,r.InformationAccuracy,r.Recommended,status=r.State,r.CreatedAt,r.Version,r.PhotoMediaId}).ToListAsync(ct);
  var reviewIds=rows.Select(r=>r.Id).ToArray();var photoIds=rows.Where(r=>r.PhotoMediaId!=null).Select(r=>r.PhotoMediaId!.Value).ToArray();
  var photos=mine?await db.MediaAssets.AsNoTracking().Where(m=>photoIds.Contains(m.Id)&&m.UploadedById==owner&&m.AvailabilityState=="private-review"&&m.Length!=null).Select(m=>new UserMediaData(m.Id,m.OriginalName!,m.ContentType!,m.Length!.Value,"/api/users/me/media/"+m.Id+"/download",true)).ToListAsync(ct):new List<UserMediaData>();
  var features=await db.ReviewAccessibilityFeatures.AsNoTracking().Where(f=>reviewIds.Contains(f.ReviewId)).Select(f=>new{f.ReviewId,f.FeatureKey}).ToListAsync(ct);var byReview=features.ToLookup(f=>f.ReviewId);var byPhoto=photos.ToDictionary(m=>m.Id);
  await tx.CommitAsync(ct);return new{total,page,pageSize,items=rows.Select(r=>new{r.Id,userId=mine?r.UserId:null,r.BranchId,r.visitId,r.Rating,r.Title,r.Comment,r.InformationAccuracy,r.Recommended,r.status,r.CreatedAt,r.Version,photo=r.PhotoMediaId is Guid key?byPhoto.GetValueOrDefault(key):null,accessibilityFeatures=byReview[r.Id].Select(f=>f.FeatureKey).ToArray()}).ToArray()};
 }
 public async Task<object> SaveReviewAsync(string owner,Guid? id,Guid? expected,ReviewInput input,CancellationToken ct)
 {
  if(input.Rating is <1 or >5)throw Invalid("Rating must be 1–5.");Text(input.Title,120);Text(input.Comment,500,true);if(input.Comment.Trim().Length<3)throw Invalid("Review comment must be 3–500 characters.");Text(input.InformationAccuracy,100);Text(input.Recommended,100);
  var allowedFeatures=new[]{"Accessible Entrance","Entrance Ramp","Accessible Parking","Elevator","Accessible Restroom","Staff Assistance"};if(input.AccessibilityFeatures?.Any(f=>!allowedFeatures.Contains(f,StringComparer.Ordinal))==true)throw Invalid("Select a supported accessibility feature.");
  if(input.InformationAccuracy is not(null or "" or "Accurate" or "Partially Accurate" or "Not Accurate")||input.Recommended is not(null or "" or "Yes" or "No"))throw Invalid("Select a supported review response.");
  if(input.AccessibilityFeatures?.Count>50||input.AccessibilityFeatures?.Any(x=>string.IsNullOrWhiteSpace(x)||x.Length>100)==true)throw Invalid("Invalid accessibility feature selection.");
  var sqlServer = db.Database.IsSqlServer();
  await using var tx = await db.Database.BeginTransactionAsync(
   sqlServer ? IsolationLevel.ReadCommitted : IsolationLevel.Serializable, ct);
  // Serialize writes per visit on the existing booking row. Serializable reads
  // of missing reviews can deadlock when two submissions subsequently insert.
  var bookings = sqlServer
   ? db.Set<Booking>().FromSqlInterpolated($"""
     SELECT * FROM [dbo].[Bookings] WITH (UPDLOCK,HOLDLOCK)
     WHERE [Id]={input.BookingId} AND [UserId]={owner}
     """)
   : db.Set<Booking>();
  var booking=await bookings.AsNoTracking().Where(b=>b.Id==input.BookingId&&b.UserId==owner&&!b.IsDeleted&&b.Status=="completed").Select(b=>new{b.Id,b.BranchId}).SingleOrDefaultAsync(ct)??throw new ResourceFailure(409,"REVIEW_INELIGIBLE","A completed visit owned by this account is required.");
  VisitReview review;
  if(id is Guid key){review=await db.VisitReviews.SingleOrDefaultAsync(r=>r.Id==key&&r.UserId==owner&&!r.IsDeleted,ct)??throw Missing();if(review.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Review changed; reload.");if(review.ModerationLocked)throw new ResourceFailure(409,"REVIEW_LOCKED","Administrator-approved feedback cannot be edited.");if(review.BookingId!=booking.Id)throw Invalid("A review cannot move to another visit.");}
  else{
   var previous=await db.VisitReviews.SingleOrDefaultAsync(r=>r.BookingId==booking.Id&&r.UserId==owner,ct);
   if(previous is not null&&!previous.IsDeleted)throw new ResourceFailure(409,"DUPLICATE_REVIEW","This visit already has a review.");
   if(previous is not null){if(previous.ModerationLocked)throw new ResourceFailure(409,"REVIEW_LOCKED","Approved review cannot be replaced.");db.ReviewModerationEvents.Add(new(){ReviewId=previous.Id,ActorId=owner,Action="owner-recreated",Reason=System.Text.Json.JsonSerializer.Serialize(new{previous.Title,previous.Comment,previous.Rating,previous.State})});review=previous;review.IsDeleted=false;}
   else{review=new(){UserId=owner,BranchId=booking.BranchId,BookingId=booking.Id};db.VisitReviews.Add(review);}
  }
  await Attachment(owner,input.PhotoMediaId,"review",ct);
  review.Rating=input.Rating;review.Title=input.Title;review.Comment=input.Comment.Trim();review.InformationAccuracy=input.InformationAccuracy;review.Recommended=input.Recommended;review.State="Pending";review.PhotoMediaId=input.PhotoMediaId;
  var old=await db.ReviewAccessibilityFeatures.Where(f=>f.ReviewId==review.Id).ToListAsync(ct);var selected=(input.AccessibilityFeatures??[]).Distinct().ToArray();db.RemoveRange(old.Where(f=>!selected.Contains(f.FeatureKey)));
  foreach(var f in selected.Where(f=>old.All(x=>x.FeatureKey!=f)))db.ReviewAccessibilityFeatures.Add(new(){ReviewId=review.Id,FeatureKey=f});
  
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{review.Id,review.Version,status=review.State};
 }
 public async Task DeleteReviewAsync(string owner,Guid id,Guid expected,CancellationToken ct)
 {var r=await db.VisitReviews.SingleOrDefaultAsync(x=>x.Id==id&&x.UserId==owner&&!x.IsDeleted,ct)??throw Missing();if(r.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Review changed.");if(r.ModerationLocked)throw new ResourceFailure(409,"REVIEW_LOCKED","Approved review cannot be deleted.");r.IsDeleted=true;await db.SaveChangesAsync(ct);}
 public async Task<object> ReportsAsync(string owner,CancellationToken ct,int page=1,int pageSize=100)
 {
  Page(page,pageSize);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var query=db.AccessibilityReports.AsNoTracking().Where(x=>x.UserId==owner&&x.State!="Deleted");var total=await query.CountAsync(ct);
  var rows=await query.OrderByDescending(x=>x.CreatedAt).ThenBy(x=>x.Id).Skip((page-1)*pageSize).Take(pageSize).Select(x=>new{x.Id,x.BranchId,x.BookingId,x.Subject,x.Description,x.IssueType,x.Severity,x.ObservedDate,status=x.State,x.CreatedAt,x.Version}).ToListAsync(ct);var ids=rows.Select(x=>x.Id).ToArray();
  var photos=await(from link in db.AccessibilityReportMedia.AsNoTracking() join m in db.MediaAssets.AsNoTracking() on link.MediaAssetId equals m.Id where ids.Contains(link.ReportId)&&m.UploadedById==owner&&m.AvailabilityState=="private-accessibility-report"&&m.Length!=null orderby link.Id select new{link.ReportId,photo=new UserMediaData(m.Id,m.OriginalName!,m.ContentType!,m.Length!.Value,"/api/users/me/media/"+m.Id+"/download",true)}).ToListAsync(ct);var lookup=photos.ToLookup(x=>x.ReportId);
  await tx.CommitAsync(ct);return new{total,page,pageSize,items=rows.Select(x=>new{x.Id,x.BranchId,x.BookingId,x.Subject,x.Description,x.IssueType,x.Severity,x.ObservedDate,x.status,x.CreatedAt,x.Version,photo=lookup[x.Id].Select(m=>m.photo).FirstOrDefault()}).ToArray()};
 }

 public async Task<object> EditReportAsync(string owner,Guid id,Guid expected,ReportInput input,CancellationToken ct)
 {
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var r=await db.AccessibilityReports.SingleOrDefaultAsync(x=>x.Id==id&&x.UserId==owner&&x.State!="Deleted",ct)??throw Missing();
  if(r.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Report changed; reload.");if(r.State!="Open")throw new ResourceFailure(409,"REPORT_LOCKED","Reviewed reports cannot be edited.");
  if(r.BranchId!=input.BranchId||r.BookingId!=input.BookingId)throw Invalid("The report cannot move to another place/visit.");
  Text(input.Subject,500,true);Text(input.Description,10000,true);Text(input.IssueType,100);Text(input.Severity,100);
  if(!string.IsNullOrEmpty(input.ObservedDate)&&!DateOnly.TryParseExact(input.ObservedDate,"yyyy-MM-dd",out _))throw Invalid("Invalid observation date.");
  await Attachment(owner,input.PhotoMediaId,"accessibility-report",ct);
  r.Subject=input.Subject;r.Description=input.Description;r.IssueType=input.IssueType;r.Severity=input.Severity;r.ObservedDate=string.IsNullOrEmpty(input.ObservedDate)?null:DateOnly.ParseExact(input.ObservedDate,"yyyy-MM-dd");
  var links=await db.AccessibilityReportMedia.Where(m=>m.ReportId==id).ToListAsync(ct);db.RemoveRange(links.Where(m=>m.MediaAssetId!=input.PhotoMediaId));if(input.PhotoMediaId is Guid file&&links.All(m=>m.MediaAssetId!=file))db.AccessibilityReportMedia.Add(new(){ReportId=id,MediaAssetId=file});
  
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{r.Id,r.Version,status=r.State};
 }
 public async Task DeleteReportAsync(string owner,Guid id,Guid expected,CancellationToken ct)
 {var r=await db.AccessibilityReports.SingleOrDefaultAsync(x=>x.Id==id&&x.UserId==owner&&x.State!="Deleted",ct)??throw Missing();if(r.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Report changed.");if(r.State!="Open")throw new ResourceFailure(409,"REPORT_LOCKED","Reviewed reports cannot be deleted.");r.State="Deleted";await db.SaveChangesAsync(ct);}
 public async Task<object> CreateReportAsync(string owner,ReportInput input,CancellationToken ct)
 {
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  Text(input.Subject,500,true);Text(input.Description,10000,true);Text(input.IssueType,100);Text(input.Severity,100);
  if(input.BranchId is Guid branch&&!await CatalogReader.Published(db).AnyAsync(b=>b.Id==branch,ct))throw Missing();
  if(input.BookingId is Guid booking&&!await db.Set<Booking>().AnyAsync(b=>b.Id==booking&&b.UserId==owner&&(input.BranchId==null||b.BranchId==input.BranchId),ct))throw Missing();
  DateOnly? date=null;if(!string.IsNullOrEmpty(input.ObservedDate)){if(!DateOnly.TryParseExact(input.ObservedDate,"yyyy-MM-dd",out var parsed))throw Invalid("Invalid observation date.");date=parsed;}
  await Attachment(owner,input.PhotoMediaId,"accessibility-report",ct);
  var report=new AccessibilityReport{UserId=owner,BranchId=input.BranchId,BookingId=input.BookingId,Subject=input.Subject.Trim(),Description=input.Description.Trim(),IssueType=input.IssueType,Severity=input.Severity,ObservedDate=date,State="Open"};db.Add(report);if(input.PhotoMediaId is Guid file)db.AccessibilityReportMedia.Add(new(){ReportId=report.Id,MediaAssetId=file});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{report.Id,report.Version,status=report.State};
 }
 async Task Attachment(string owner,Guid? id,string purpose,CancellationToken ct)
 {
  if(id is not Guid key)return;
  if(!await db.MediaAssets.AsNoTracking().AnyAsync(m=>m.Id==key&&m.UploadedById==owner&&m.AvailabilityState=="private-"+purpose&&m.StorageKey!=null,ct))throw Missing();
  if(media is null)throw new ResourceFailure(503,"MEDIA_UNAVAILABLE","Private media service is unavailable.");await media.DownloadAsync(owner,key,ct);
 }
 public async Task<object> SubmitPlaceAsync(string owner,PlaceInput input,CancellationToken ct)
 {Text(input.Name,500,true);Text(input.Address,10000);Text(input.City,500);Text(input.Description,10000);Text(input.AccessibilityNotes,10000);if(input.PlaceType!=null&&!new[]{"Government","Healthcare","Bank","Education","Shopping","Other"}.Contains(input.PlaceType,StringComparer.Ordinal))throw Invalid("Unsupported place classification.");if(input.Latitude is < -90 or >90||input.Longitude is < -180 or >180)throw Invalid("Invalid coordinates.");var p=new PlaceSubmission{UserId=owner,Name=input.Name.Trim(),Address=input.Address,City=input.City,Latitude=input.Latitude,Longitude=input.Longitude,Description=input.Description,PlaceType=input.PlaceType,AccessibilityNotes=input.AccessibilityNotes,State="pending"};db.Add(p);await db.SaveChangesAsync(ct);return new{p.Id,p.Version,status=p.State};}
 IQueryable<JobVacancy> OpenJobs()=>db.JobVacancies.AsNoTracking().Where(v=>v.State=="published"&&db.Set<Organization>().Any(o=>o.Id==v.OrganizationId&&!o.IsDeleted&&o.Status=="active"&&o.ApprovalStatus=="approved"));
 public async Task<object> JobsAsync(CancellationToken ct, int page = 1, int pageSize = 100)
 {
  Page(page, pageSize);
  var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "Asia/Amman").DateTime);
  var query = OpenJobs();
  var total = await query.CountAsync(ct);

  // Keep the existing ordering, pagination, public-job eligibility and DTO contract.
  // Retrieve only the current page before counting applications for those vacancies.
  var rows = await query.OrderBy(v => v.ClosingDate).ThenBy(v => v.Id)
   .Skip((page - 1) * pageSize).Take(pageSize)
   .Select(v => new
   {
    v.Id, v.OrganizationId,
    organizationName = db.Set<Organization>().Where(o => o.Id == v.OrganizationId).Select(o => o.Name).FirstOrDefault(),
    v.BranchId, v.Title, v.Description, v.Responsibilities, v.Qualifications, v.Skills,
    v.EmploymentType, v.WorkArrangement, v.Positions, v.ClosingDate, v.Accommodations,
    status = v.State, v.Version,
    questions = db.VacancyQuestions.Where(q => q.VacancyId == v.Id).OrderBy(q => q.Position)
     .Select(q => new { q.Id, q.Label, q.Required }).ToList()
   }).ToListAsync(ct);

  var vacancyIds = rows.Select(v => v.Id).ToArray();
  var applicationCounts = vacancyIds.Length == 0
   ? new Dictionary<Guid, int>()
   : await db.JobApplications.AsNoTracking().Where(a => vacancyIds.Contains(a.VacancyId))
      .GroupBy(a => a.VacancyId)
      .Select(g => new { VacancyId = g.Key, Count = g.Count() })
      .ToDictionaryAsync(g => g.VacancyId, g => g.Count, ct);

  var items = rows.Select(v =>
  {
   var registeredCount = applicationCounts.GetValueOrDefault(v.Id);
   var remainingSeats = Math.Max(0, v.Positions - registeredCount);
   return new
   {
    v.Id, v.OrganizationId, v.organizationName, v.BranchId, v.Title, v.Description,
    v.Responsibilities, v.Qualifications, v.Skills, v.EmploymentType, v.WorkArrangement,
    v.Positions, registeredCount, remainingSeats,
    registrationOpen = remainingSeats > 0 && v.ClosingDate >= today,
    v.ClosingDate, v.Accommodations, v.status, v.Version, v.questions
   };
  }).ToArray();
  return new { total, page, pageSize, items };
 }
 public async Task<object> ApplicationsAsync(string owner,CancellationToken ct,int page=1,int pageSize=100){Page(page,pageSize);var query=db.JobApplications.AsNoTracking().Where(a=>a.UserId==owner);var total=await query.CountAsync(ct);return new{total,page,pageSize,items=await query.OrderByDescending(a=>a.CreatedAt).ThenBy(a=>a.Id).Skip((page-1)*pageSize).Take(pageSize).Select(a=>new{a.Id,a.VacancyId,a.OrganizationId,title=a.TitleSnapshot,a.Decision,a.CandidateMessage,a.EmploymentStatus,a.EmploymentStartAt,a.CreatedAt,a.Version}).ToListAsync(ct)};}
 public async Task<object> ApplyAsync(string owner,Guid vacancy,JobApplyInput input,CancellationToken ct)
 {
  if(!input.Consent)throw Invalid("Explicit information-sharing consent is required.");if(input.Answers is null||input.Answers.Count>20||input.Answers.Any(a=>a.Answer?.Length>10000)||input.Answers.Select(a=>a.QuestionId).Distinct().Count()!=input.Answers.Count)throw Invalid("Invalid application answers.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  // Serialize submissions on the existing vacancy PK before counting its registrations.
  var locked=await(db.Database.IsSqlServer()?db.JobVacancies.FromSqlInterpolated($"SELECT * FROM [dbo].[JobVacancies] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={vacancy}"):db.JobVacancies.Where(v=>v.Id==vacancy)).SingleOrDefaultAsync(ct);
  if(locked is null||!await OpenJobs().AnyAsync(v=>v.Id==vacancy,ct))throw Missing();var v=locked;
  var today=DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow,"Asia/Amman").DateTime);if(v.ClosingDate<today)throw new ResourceFailure(409,"VACANCY_CLOSED","This vacancy has closed.");
  if(await db.JobApplications.AnyAsync(a=>a.VacancyId==vacancy&&a.UserId==owner,ct))throw new ResourceFailure(409,"DUPLICATE_APPLICATION","Already applied, including archived applications.");
  if(v.Positions<1||await db.JobApplications.CountAsync(a=>a.VacancyId==vacancy,ct)>=v.Positions)throw new ResourceFailure(409,"VACANCY_FULL","Registration is closed: all vacancy seats have been filled.");
  var profile=await db.UserProfiles.AsNoTracking().Include(p=>p.Career).SingleOrDefaultAsync(p=>p.UserId==owner,ct)??throw new ResourceFailure(409,"PROFILE_REQUIRED","Complete your profile first.");if(profile.Version!=input.ProfileVersion)throw new ResourceFailure(412,"PROFILE_CHANGED","Profile changed after preview.");
  var user=await db.Users.AsNoTracking().Where(u=>u.Id==owner).Select(u=>new{u.Email,u.EmailConfirmed}).SingleAsync(ct);if(string.IsNullOrWhiteSpace(user.Email)||string.IsNullOrWhiteSpace(profile.ContactPhone))throw Invalid("Profile contact email and phone are required.");
  var questions=await db.VacancyQuestions.AsNoTracking().Where(q=>q.VacancyId==vacancy).OrderBy(q=>q.Position).Select(q=>new{q.Id,q.Label,q.Required}).ToListAsync(ct);
  if(input.Answers.Any(a=>questions.All(q=>q.Id!=a.QuestionId))||questions.Any(q=>q.Required&&!input.Answers.Any(a=>a.QuestionId==q.Id&&!string.IsNullOrWhiteSpace(a.Answer))))throw Invalid("Answer every required question.");
  var app=new JobApplication{VacancyId=vacancy,OrganizationId=v.OrganizationId,UserId=owner,TitleSnapshot=v.Title,Decision="pending",ConsentConfirmedAt=DateTimeOffset.UtcNow};db.Add(app);
  var cv=await db.UserCvDocuments.AsNoTracking().Where(d=>d.UserId==owner&&d.IsCurrent&&!d.DeletionPending).Select(d=>new{d.Id,d.OriginalName,d.Sha256}).SingleOrDefaultAsync(ct);
  var c=profile.Career;db.ApplicationProfileSnapshots.Add(new(){ApplicationId=app.Id,DisplayName=profile.Name,Email=user.Email!,Phone=profile.ContactPhone,City=c.City,EducationLevel=c.EducationLevel,University=c.University,Major=c.Major,GraduationYear=c.GraduationYear,Gpa=c.Gpa,EmploymentStatus=c.EmploymentStatus,YearsExperience=c.YearsExperience,Skills=c.Skills,LinkedInUrl=c.LinkedinUrl,PortfolioUrl=c.PortfolioUrl,ProfessionalSummary=c.ProfessionalSummary,CvVersionReference=cv?.Id.ToString(),CvOriginalName=cv?.OriginalName,CvContentHash=cv?.Sha256});
  foreach(var q in questions)db.ApplicationAnswers.Add(new(){ApplicationId=app.Id,VacancyId=vacancy,QuestionId=q.Id,Answer=input.Answers.SingleOrDefault(a=>a.QuestionId==q.Id)?.Answer??"",QuestionLabelSnapshot=q.Label,RequiredSnapshot=q.Required});
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{app.Id,app.Version,app.Decision};
 }
}

