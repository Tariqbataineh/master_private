using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Wusool.Application.Billing;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed class CatalogManagement(WusoolDbContext db,IOrganizationAccess access,ISubscriptions subscriptions,UserManager<IdentityUser> users):ICatalogManagement
{
    private static ResourceFailure Missing()=>new(404,"NOT_FOUND","The resource was not found or is outside your scope.");
    private static ResourceFailure Conflict()=>new(412,"CONFLICT","The resource changed. Reload before retrying.");
    private static void Admin(ManagementActor actor){if(!actor.IsAdmin)throw new ResourceFailure(403,"FORBIDDEN","Administrator authorization is required.");}
    private static string? Clean(string? value,int maximum)
    {var result=value?.Trim();if(result?.Length>maximum)throw new ResourceFailure(400,"VALIDATION_ERROR","A field exceeds its supported length.");return string.IsNullOrEmpty(result)?null:result;}
    private static void Contacts(string? email,string? website)
    {
        if(email is not null&&!new EmailAddressAttribute().IsValid(email))throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid contact email.");
        if(website is not null&&(!Uri.TryCreate(website,UriKind.Absolute,out var uri)||uri.Scheme is not("http" or "https")||uri.UserInfo.Length!=0))throw new ResourceFailure(400,"VALIDATION_ERROR","Use an HTTP(S) public website without embedded credentials.");
    }
    private static void Location(decimal? latitude,decimal? longitude)
    {if(latitude.HasValue!=longitude.HasValue||latitude is <29.18m or >33.38m||longitude is <34.95m or >39.31m)throw new ResourceFailure(400,"LOCATION_OUTSIDE_BOUNDS","Provide a coordinate pair within the original supported approximate Jordan bounds, or leave both coordinates empty.");}
    private static void ValidateOrganization(OrganizationEdit input)
    {
        static string Text(string? s)=>s?.Trim()??"";
        var phone=Regex.Replace(Text(input.Phone),@"[\s()-]","",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
        if(Text(input.Name).Length is <2 or >120||Text(input.City).Length is <2 or >80||Text(input.Address).Length is <3 or >250||Text(input.Type).Length==0||Text(input.Notes).Length>1000||Text(input.Email).Length>254||
            !Regex.IsMatch(Text(input.Email),@"^[^\s@]+@[^\s@]+\.[^\s@]+$",RegexOptions.CultureInvariant|RegexOptions.NonBacktracking)||
            !Regex.IsMatch(phone,@"^(?:07[789][0-9]{7}|\+9627[789][0-9]{7}|\+[0-9]{8,15})$",RegexOptions.CultureInvariant|RegexOptions.NonBacktracking))throw new ResourceFailure(400,"VALIDATION_ERROR","Check the organization name (2–120), contact email/phone, city (2–80), address (3–250), type and notes (at most 1000).");
        if(!string.IsNullOrWhiteSpace(input.Website)&&(!Uri.TryCreate(input.Website.Trim(),UriKind.Absolute,out var website)||!website.Host.Contains('.')))throw new ResourceFailure(400,"VALIDATION_ERROR","A public website requires a complete HTTP(S) address with a domain name.");
    }
    // Shared preflight for the create-only import UI; the normal mutation path remains authoritative.
    public static void ValidateImport(OrganizationEdit input)
    {
        ValidateOrganization(input);Location(input.Latitude,input.Longitude);Contacts(Clean(input.Email,254),Clean(input.Website,2048));
        Clean(input.Type,200);Clean(input.PublicDescription,10000);Clean(input.Governorate,500);Clean(input.GooglePlaceId,500);
    }
    public static void ValidateImport(BranchEdit input)
    {
        Location(input.Latitude,input.Longitude);Contacts(Clean(input.Email,254),null);
        if(Clean(input.Name,500)==null)throw new ResourceFailure(400,"VALIDATION_ERROR","Branch name is required.");
        Clean(input.Code,100);Clean(input.Type,200);Clean(input.City,500);Clean(input.District,500);Clean(input.Address,2000);Clean(input.Phone,100);Clean(input.Description,10000);Clean(input.Governorate,500);Clean(input.GooglePlaceId,500);
        if(input.Active||input.DetailsComplete)throw new ResourceFailure(400,"IMPORT_DRAFT_REQUIRED","Imported branches must be inactive, incomplete drafts. Complete and review them through branch management.");
        if(input.Services is null||input.Services.Count>500||input.Services.Any(s=>string.IsNullOrWhiteSpace(s)||s.Trim().Length>500||CatalogLimits.Key(s).Length<2))throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid declared services.");
        if(input.Services.Select(CatalogLimits.Key).Distinct().Count()>4)throw new ResourceFailure(409,"SERVICE_LIMIT","A branch may have at most four distinct services.");
    }
    private void Audit(ManagementActor actor,string action,string type,string id,string? reason=null)=>db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor.UserId,Action=action,ResourceType=type,ResourceId=id,Reason=reason,OccurredAt=DateTimeOffset.UtcNow});
    private async Task CloseHours(ManagementActor actor,IQueryable<Guid> branches,string reason,CancellationToken ct)
    {
        var pending=db.Set<HoursChangeRequest>().Where(r=>branches.Contains(r.BranchId)&&r.Status=="pending");var ids=await pending.Select(r=>r.Id).ToArrayAsync(ct);if(ids.Length==0)return;
        var now=DateTimeOffset.UtcNow;var version=Guid.NewGuid();
        await pending.ExecuteUpdateAsync(set=>set.SetProperty(r=>r.Status,"superseded").SetProperty(r=>r.ReviewReason,reason).SetProperty(r=>r.ReviewedById,actor.UserId).SetProperty(r=>r.ReviewedAt,now).SetProperty(r=>r.Version,version).SetProperty(r=>r.Revision,r=>r.Revision+1),ct);
        foreach(var id in ids)Audit(actor,"supersede-removed-resource-hours","hours-request",id.ToString(),reason);
    }
    private static OrganizationData Dto(Organization o)=>new(o.Id,new(o.Name,o.Type,o.ContactEmail,o.ContactPhone,o.City,o.Address,o.Website,o.Notes,o.PublicDescription,o.Governorate,o.GooglePlaceId,o.Latitude,o.Longitude),o.Status,o.ApprovalStatus,o.RepresentativeUserId,o.Version);
    private static BranchData Dto(Branch b)=>new(b.Id,b.OrganizationId,new(b.Name,b.Code,b.Type,b.City,b.District,b.Address,b.Phone,b.Email,b.Description,b.Governorate,b.GooglePlaceId,b.Latitude,b.Longitude,b.Active,b.DetailsComplete,b.DeclaredServices.Where(s=>!s.IsArchived).OrderBy(s=>s.Position).Select(s=>s.Name).ToArray()),b.Status,b.IsPublished,b.CreatedAt,b.UpdatedAt,b.Version,b.HoursRevision,b.OperatingScheduleId.HasValue);
    private static MemberData Dto(OrganizationMembership m)=>new(m.Id,m.UserId,m.MembershipRole,m.Active,m.AllBranches,m.Branches.Select(b=>b.BranchId).Order().ToArray(),new(m.ServiceManagement,m.BookingManagement,m.QueueManagement,m.AccessibilityEvidence,m.Reporting,m.AuditHistory),m.Version);
    private async Task<MembershipContext?> Scope(ManagementActor actor,Guid organization,CancellationToken ct)
    {
        if(actor.IsAdmin)return null;
        var context=await access.ContextAsync(actor.UserId,ct);
        if(context is null||context.OrganizationId!=organization||context.OrganizationStatus is "blocked" or "suspended" or "disabled")throw Missing();
        return context;
    }
    private async Task WriteScope(ManagementActor actor,Guid organization,Guid? branch,CancellationToken ct)
    {
        if(actor.IsAdmin)return;
        var context=await Scope(actor,organization,ct);
        if(context!.OrganizationStatus!="active"||context.ApprovalStatus!="approved")throw new ResourceFailure(403,"ORGANIZATION_PENDING","An active approved organization is required.");
        if(!context.Permissions.ServiceManagement||(branch is Guid id&&!context.AllBranches&&!context.BranchIds.Contains(id)))throw Missing();
        if(!await subscriptions.AllowsAsync(organization,"serviceManagement",ct))throw new ResourceFailure(403,"ENTITLEMENT_REQUIRED","An active service-management entitlement is required.");
    }
    public async Task<CatalogPage<OrganizationData>> OrganizationsAsync(ManagementActor actor,int page,int pageSize,CancellationToken ct)
    {
        Admin(actor);
        var q=db.Set<Organization>().AsNoTracking().Where(o=>!o.IsDeleted);var count=await q.CountAsync(ct);
        var rows=await q.OrderBy(o=>o.Name).ThenBy(o=>o.Id).Skip((page-1)*pageSize).Take(pageSize).Select(o=>new OrganizationData(o.Id,new(o.Name,o.Type,o.ContactEmail,o.ContactPhone,o.City,o.Address,o.Website,o.Notes,o.PublicDescription,o.Governorate,o.GooglePlaceId,o.Latitude,o.Longitude),o.Status,o.ApprovalStatus,o.RepresentativeUserId,o.Version)).ToListAsync(ct);
        return new(rows,count,page,pageSize);
    }
    public async Task<CatalogPage<AssignableAccount>> AccountsAsync(ManagementActor actor,int page,int pageSize,CancellationToken ct)
    {
        Admin(actor);
        var q=db.Users.AsNoTracking().Where(u=>db.UserRoles.Count(ur=>ur.UserId==u.Id)==1&&db.UserRoles.Any(ur=>ur.UserId==u.Id&&db.Roles.Any(r=>r.Id==ur.RoleId&&(r.Name=="User"||r.Name=="Organization"))));
        var count=await q.CountAsync(ct);
        var rows=await q.OrderBy(u=>u.Id).Skip((page-1)*pageSize).Take(pageSize).Select(u=>new AssignableAccount(u.Id,u.Email,db.UserProfiles.Where(p=>p.UserId==u.Id).Select(p=>p.Name).SingleOrDefault(),db.UserRoles.Where(ur=>ur.UserId==u.Id).Join(db.Roles,ur=>ur.RoleId,r=>r.Id,(_,r)=>r.Name!).Single())).ToListAsync(ct);
        return new(rows,count,page,pageSize);
    }
    public async Task<CatalogPage<OrganizationMemberData>> AllMembersAsync(ManagementActor actor,int page,int pageSize,CancellationToken ct)
    {
        Admin(actor);var q=db.Set<OrganizationMembership>().AsNoTracking().Where(m=>!m.Organization.IsDeleted);var count=await q.CountAsync(ct);
        var rows=await q.OrderBy(m=>m.Id).Skip((page-1)*pageSize).Take(pageSize).Select(m=>new OrganizationMemberData(m.OrganizationId,new(m.Id,m.UserId,m.MembershipRole,m.Active,m.AllBranches,m.Branches.Select(b=>b.BranchId).ToList(),new(m.ServiceManagement,m.BookingManagement,m.QueueManagement,m.AccessibilityEvidence,m.Reporting,m.AuditHistory),m.Version))).ToListAsync(ct);return new(rows,count,page,pageSize);
    }
    public async Task<OrganizationData> OrganizationAsync(ManagementActor actor,Guid id,CancellationToken ct)
    {await Scope(actor,id,ct);return await db.Set<Organization>().AsNoTracking().Where(o=>o.Id==id&&!o.IsDeleted).Select(o=>new OrganizationData(o.Id,new(o.Name,o.Type,o.ContactEmail,o.ContactPhone,o.City,o.Address,o.Website,actor.IsAdmin?o.Notes:null,o.PublicDescription,o.Governorate,o.GooglePlaceId,o.Latitude,o.Longitude),o.Status,o.ApprovalStatus,o.RepresentativeUserId,o.Version)).SingleOrDefaultAsync(ct)??throw Missing();}
    public async Task<OrganizationData> SaveOrganizationAsync(ManagementActor actor,Guid? id,Guid? expected,OrganizationEdit input,Guid? creationKey,CancellationToken ct)
    {
        Admin(actor);ValidateOrganization(input);Location(input.Latitude,input.Longitude);var email=Clean(input.Email,254);var website=Clean(input.Website,2048);Contacts(email,website);
        await using var tx=db.Database.CurrentTransaction==null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        if(db.Database.CurrentTransaction!.GetDbTransaction().IsolationLevel!=IsolationLevel.Serializable)throw new InvalidOperationException("Serializable catalog transaction required.");
        var hash=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input));
        if(!id.HasValue){if(creationKey is null||creationKey==Guid.Empty)throw new ResourceFailure(400,"IDEMPOTENCY_REQUIRED","A unique creation command is required.");var previous=await db.Set<Organization>().AsNoTracking().SingleOrDefaultAsync(o=>o.CreatedByUserId==actor.UserId&&o.CreationKey==creationKey,ct);if(previous is not null){if(previous.IsDeleted||previous.CreationHash is null||!CryptographicOperations.FixedTimeEquals(previous.CreationHash,hash))throw new ResourceFailure(409,"IDEMPOTENCY_CONFLICT","This command was already used for another request or an archived record.");if(tx!=null)await tx.CommitAsync(ct);return Dto(previous);}}
        var o=id is Guid key?await db.Set<Organization>().SingleOrDefaultAsync(o=>o.Id==key&&!o.IsDeleted,ct)??throw Missing():new Organization{Id=Guid.NewGuid(),Status="pending",ApprovalStatus="pending"};
        if(id.HasValue&&o.Version!=expected)throw Conflict();
        // Admin-created organizations must not reserve an email already assigned
        // to another user or organization. An unchanged legacy contact is allowed.
        if(email is not null&&(!id.HasValue||!string.Equals(o.ContactEmail?.Trim(),email,StringComparison.OrdinalIgnoreCase))){
            var normalizedEmail=email.ToUpperInvariant();
            if(await db.Set<Organization>().AsNoTracking().AnyAsync(other=>other.Id!=o.Id&&other.ContactEmail!=null&&other.ContactEmail.ToUpper()==normalizedEmail,ct)
               ||await db.Users.AsNoTracking().AnyAsync(user=>user.NormalizedEmail==normalizedEmail&&(o.RepresentativeUserId==null||user.Id!=o.RepresentativeUserId),ct))
                throw new ResourceFailure(409,"EMAIL_ALREADY_RESERVED","This email is already assigned to an account or organization.");
        }
        if(!id.HasValue)db.Add(o);
        if(!id.HasValue){o.CreatedByUserId=actor.UserId;o.CreationKey=creationKey;o.CreationHash=hash;}
        o.Name=Clean(input.Name,500)??throw new ResourceFailure(400,"VALIDATION_ERROR","Organization name is required.");o.Type=Clean(input.Type,200);o.ContactEmail=email;o.ContactPhone=Clean(input.Phone,100);
        o.City=Clean(input.City,500);o.Address=Clean(input.Address,2000);o.Website=website;o.Notes=Clean(input.Notes,10000);o.PublicDescription=Clean(input.PublicDescription,10000);
        o.Governorate=Clean(input.Governorate,500);o.GooglePlaceId=Clean(input.GooglePlaceId,500);o.Latitude=input.Latitude;o.Longitude=input.Longitude;o.Version=Guid.NewGuid();
        Audit(actor,id.HasValue?"edit-organization":"create-organization","organization",o.Id.ToString());await db.SaveChangesAsync(ct);if(tx!=null)await tx.CommitAsync(ct);return Dto(o);
    }
    public async Task<OrganizationData> ReviewOrganizationAsync(ManagementActor actor,Guid id,Guid expected,string status,string approvalStatus,string reason,CancellationToken ct)
    {
        Admin(actor);var explanation=Clean(reason,4000)??throw new ResourceFailure(400,"VALIDATION_ERROR","A recorded decision reason is required.");
        if(status is not("active" or "pending" or "rejected" or "blocked" or "suspended" or "disabled")||approvalStatus is not("pending" or "approved" or "rejected"))throw new ResourceFailure(400,"VALIDATION_ERROR","Unsupported organization decision.");
        if(status=="active"&&approvalStatus!="approved"||status=="rejected"&&approvalStatus!="rejected")throw new ResourceFailure(400,"VALIDATION_ERROR","Active/rejected organization decisions must carry the matching approval result.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);var o=await db.Set<Organization>().SingleOrDefaultAsync(o=>o.Id==id&&!o.IsDeleted,ct)??throw Missing();if(o.Version!=expected)throw Conflict();
        if(o.ApprovalStatus!=approvalStatus)db.Add(new OrganizationNotification{Id=Guid.NewGuid(),OrganizationId=id,CreatedById=actor.UserId,Type="system",Title="Application decision",Message=approvalStatus,CreatedAt=DateTimeOffset.UtcNow,Version=Guid.NewGuid()});
        o.Status=status;o.ApprovalStatus=approvalStatus;o.Version=Guid.NewGuid();Audit(actor,"review-organization","organization",id.ToString(),explanation);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Dto(o);
    }
    public async Task ArchiveOrganizationAsync(ManagementActor actor,Guid id,Guid expected,string reason,CancellationToken ct)
    {
        Admin(actor);var explanation=Clean(reason,4000)??throw new ResourceFailure(400,"VALIDATION_ERROR","An archive reason is required.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var o=await db.Set<Organization>().SingleOrDefaultAsync(o=>o.Id==id&&!o.IsDeleted,ct)??throw Missing();if(o.Version!=expected)throw Conflict();
        o.IsDeleted=true;o.Version=Guid.NewGuid();await CloseHours(actor,db.Set<Branch>().Where(b=>b.OrganizationId==id).Select(b=>b.Id),"The organization was archived.",ct);
        var revokedVersion=Guid.NewGuid();await db.Set<OrganizationMembership>().Where(m=>m.OrganizationId==id&&m.Active).ExecuteUpdateAsync(set=>set.SetProperty(m=>m.Active,false).SetProperty(m=>m.Version,revokedVersion),ct);
        Audit(actor,"archive-organization","organization",id.ToString(),explanation);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<IReadOnlyList<MemberData>> MembersAsync(ManagementActor actor,Guid organization,CancellationToken ct)
    {
        Admin(actor);
        return await db.Set<OrganizationMembership>().AsNoTracking().Where(m=>m.OrganizationId==organization).OrderBy(m=>m.Id)
            .Select(m=>new MemberData(m.Id,m.UserId,m.MembershipRole,m.Active,m.AllBranches,m.Branches.Select(b=>b.BranchId).ToList(),new(m.ServiceManagement,m.BookingManagement,m.QueueManagement,m.AccessibilityEvidence,m.Reporting,m.AuditHistory),m.Version)).ToListAsync(ct);
    }
    public async Task<MemberData> AssignAsync(ManagementActor actor,Guid organization,Guid? expected,bool create,RepresentativeEdit input,CancellationToken ct)
    {
        Admin(actor);var reason=Clean(input.Reason,4000)??throw new ResourceFailure(400,"VALIDATION_ERROR","An authorization reason is required.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var o=await db.Set<Organization>().SingleOrDefaultAsync(o=>o.Id==organization&&!o.IsDeleted,ct)??throw Missing();
        var user=await users.FindByIdAsync(input.AccountId)??throw Missing();var roles=await users.GetRolesAsync(user);
        if(roles.Count!=1||roles[0] is not("User" or "Organization"))throw new ResourceFailure(403,"ADMIN_PROTECTED","Only an existing ordinary or organization project account can be assigned. Admin accounts cannot be representatives.");
        if(await db.Set<OrganizationMembership>().AnyAsync(m=>m.UserId==user.Id&&m.OrganizationId!=organization&&m.Active,ct))throw new ResourceFailure(409,"ORGANIZATION_SELECTION_REQUIRED","This account already has another active organization assignment.");
        if(input.BranchIds is not null&&(input.BranchIds.Count!=input.BranchIds.Distinct().Count()||input.BranchIds.Count>1000||await db.Set<Branch>().CountAsync(b=>b.OrganizationId==organization&&!b.IsDeleted&&input.BranchIds.Contains(b.Id),ct)!=input.BranchIds.Count))throw new ResourceFailure(400,"INVALID_REFERENCE","Every branch scope must belong to this organization.");
        var m=await db.Set<OrganizationMembership>().Include(m=>m.Branches).SingleOrDefaultAsync(m=>m.OrganizationId==organization&&m.UserId==user.Id,ct);
        if(create&&m is not null)throw new ResourceFailure(409,"CONFLICT","Membership already exists.");if(!create&&m is null)throw Missing();if(!create&&m!.Version!=expected)throw Conflict();
        var sub=await subscriptions.CurrentAsync(organization,ct)??throw new ResourceFailure(403,"SUBSCRIPTION_REQUIRED","An explicit active subscription is required for representative capacity.");
        if((m is null||!m.Active)&&await db.Set<OrganizationMembership>().CountAsync(x=>x.OrganizationId==organization&&x.Active,ct)>=sub.Entitlements.OrganizationUsers)throw new ResourceFailure(409,"USER_LIMIT","The authorized representative capacity is reached.");
        if(m is null){m=new(){Id=Guid.NewGuid(),OrganizationId=organization,UserId=user.Id};db.Add(m);}
        var selected=(input.BranchIds??[]).ToHashSet();var obsolete=m.Branches.Where(b=>!selected.Contains(b.BranchId)).ToArray();db.RemoveRange(obsolete);foreach(var old in obsolete)m.Branches.Remove(old);
        foreach(var branch in selected.Except(m.Branches.Select(b=>b.BranchId)))m.Branches.Add(new(){MembershipId=m.Id,OrganizationId=organization,BranchId=branch});
        m.Active=true;m.AllBranches=input.BranchIds is null;m.MembershipRole=input.Primary?"owner":"manager";m.ServiceManagement=input.Permissions.ServiceManagement;m.BookingManagement=input.Permissions.BookingManagement;m.QueueManagement=input.Permissions.QueueManagement;m.AccessibilityEvidence=input.Permissions.AccessibilityEvidence;m.Reporting=input.Permissions.Reporting;m.AuditHistory=input.Permissions.AuditHistory;m.Version=Guid.NewGuid();
        if(!user.EmailConfirmed||!await users.HasPasswordAsync(user))throw new ResourceFailure(409,"VERIFIED_ACCOUNT_REQUIRED","A verified account with a private password is required for organization access.");
        await Wusool.Infrastructure.Profiles.OrganizationIdentityRole.AssignAsync(users,user);
        if(input.Primary){o.RepresentativeUserId=user.Id;o.Version=Guid.NewGuid();}
        else if(o.RepresentativeUserId==user.Id){o.RepresentativeUserId=null;o.Version=Guid.NewGuid();}
        if(!(await users.UpdateSecurityStampAsync(user)).Succeeded)throw new ResourceFailure(503,"AUTHENTICATION_UNAVAILABLE","Session revocation could not be confirmed.");
        Audit(actor,"assign-representative","membership",m.Id.ToString(),reason);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Dto(m);
    }
    public async Task RevokeAsync(ManagementActor actor,Guid organization,Guid membership,Guid expected,string reason,CancellationToken ct)
    {
        Admin(actor);var explanation=Clean(reason,4000)??throw new ResourceFailure(400,"VALIDATION_ERROR","A revocation reason is required.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);var m=await db.Set<OrganizationMembership>().SingleOrDefaultAsync(m=>m.Id==membership&&m.OrganizationId==organization,ct)??throw Missing();if(m.Version!=expected)throw Conflict();
        m.Active=false;m.Version=Guid.NewGuid();var organizationRow=await db.Set<Organization>().SingleAsync(o=>o.Id==organization,ct);if(organizationRow.RepresentativeUserId==m.UserId){organizationRow.RepresentativeUserId=null;organizationRow.Version=Guid.NewGuid();}var user=await users.FindByIdAsync(m.UserId)??throw Missing();if(!(await users.UpdateSecurityStampAsync(user)).Succeeded)throw new ResourceFailure(503,"AUTHENTICATION_UNAVAILABLE","Revocation failed.");
        Audit(actor,"revoke-representative","membership",m.Id.ToString(),explanation);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<IReadOnlyList<BranchData>> BranchesAsync(ManagementActor actor,Guid organization,CancellationToken ct)
    {
        var scope=await Scope(actor,organization,ct);var q=db.Set<Branch>().AsNoTracking().Where(b=>b.OrganizationId==organization&&!b.IsDeleted);
        if(scope is {AllBranches:false})q=q.Where(b=>scope.BranchIds.Contains(b.Id));
        return await q.OrderBy(b=>b.Name).ThenBy(b=>b.Id).Select(b=>new BranchData(b.Id,b.OrganizationId,new(b.Name,b.Code,b.Type,b.City,b.District,b.Address,b.Phone,b.Email,b.Description,b.Governorate,b.GooglePlaceId,b.Latitude,b.Longitude,b.Active,b.DetailsComplete,b.DeclaredServices.Where(s=>!s.IsArchived).OrderBy(s=>s.Position).Select(s=>s.Name).ToList()),b.Status,b.IsPublished,b.CreatedAt,b.UpdatedAt,b.Version,b.HoursRevision,b.OperatingScheduleId.HasValue)).ToListAsync(ct);
    }
    public async Task<CatalogPage<BranchData>> AllBranchesAsync(ManagementActor actor,int page,int pageSize,CancellationToken ct)
    {
        Admin(actor);
        var q=db.Set<Branch>().AsNoTracking().Where(b=>!b.IsDeleted&&!b.Organization.IsDeleted);var count=await q.CountAsync(ct);
        var rows=await q.OrderBy(b=>b.Name).ThenBy(b=>b.Id).Skip((page-1)*pageSize).Take(pageSize).Select(b=>new BranchData(b.Id,b.OrganizationId,new(b.Name,b.Code,b.Type,b.City,b.District,b.Address,b.Phone,b.Email,b.Description,b.Governorate,b.GooglePlaceId,b.Latitude,b.Longitude,b.Active,b.DetailsComplete,b.DeclaredServices.Where(s=>!s.IsArchived).OrderBy(s=>s.Position).Select(s=>s.Name).ToList()),b.Status,b.IsPublished,b.CreatedAt,b.UpdatedAt,b.Version,b.HoursRevision,b.OperatingScheduleId.HasValue)).ToListAsync(ct);return new(rows,count,page,pageSize);
    }
    public async Task<BranchData> BranchAsync(ManagementActor actor,Guid id,CancellationToken ct)
    {
        var q=db.Set<Branch>().AsNoTracking().Where(b=>b.Id==id&&!b.IsDeleted);
        if(!actor.IsAdmin){var context=await access.ContextAsync(actor.UserId,ct)??throw Missing();if(context.OrganizationStatus is "blocked" or "suspended" or "disabled"||!context.AllBranches&&!context.BranchIds.Contains(id))throw Missing();q=q.Where(b=>b.OrganizationId==context.OrganizationId);}
        var b=await q.Include(b=>b.DeclaredServices).SingleOrDefaultAsync(ct)??throw Missing();return Dto(b);
    }
    public async Task<BranchData> SaveBranchAsync(ManagementActor actor,Guid organization,Guid? id,Guid? expected,BranchEdit input,Guid? creationKey,CancellationToken ct)
    {
        Location(input.Latitude,input.Longitude);Contacts(Clean(input.Email,254),null);
        await using var tx=db.Database.CurrentTransaction==null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        if(db.Database.CurrentTransaction!.GetDbTransaction().IsolationLevel!=IsolationLevel.Serializable)throw new InvalidOperationException("Serializable catalog transaction required.");await WriteScope(actor,organization,id,ct);
        await CatalogLimits.LockOrganization(db,organization,ct);
        if(!await db.Set<Organization>().AnyAsync(o=>o.Id==organization&&!o.IsDeleted,ct))throw Missing();
        var hash=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input));
        if(!id.HasValue){if(creationKey is null||creationKey==Guid.Empty)throw new ResourceFailure(400,"IDEMPOTENCY_REQUIRED","A unique creation command is required.");var previous=await db.Set<Branch>().AsNoTracking().Include(b=>b.DeclaredServices).SingleOrDefaultAsync(b=>b.CreatedByUserId==actor.UserId&&b.CreationKey==creationKey,ct);if(previous is not null){if(previous.OrganizationId!=organization||previous.IsDeleted||previous.CreationHash is null||!CryptographicOperations.FixedTimeEquals(previous.CreationHash,hash))throw new ResourceFailure(409,"IDEMPOTENCY_CONFLICT","This command was already used for another request.");if(tx!=null)await tx.CommitAsync(ct);return Dto(previous);}}
        var b=id is Guid key?await db.Set<Branch>().IgnoreQueryFilters().Include(b=>b.DeclaredServices).SingleOrDefaultAsync(b=>b.Id==key&&b.OrganizationId==organization&&!b.IsDeleted,ct)??throw Missing():new Branch{Id=Guid.NewGuid(),OrganizationId=organization,Status="draft",CreatedAt=DateTimeOffset.UtcNow,BookingEnabled=true};
        if(id.HasValue&&b.Version!=expected)throw Conflict();
        if(id.HasValue&&b.Active&&!input.Active&&await db.Set<Wusool.Domain.Bookings.Booking>().AnyAsync(x=>x.BranchId==b.Id&&!x.IsDeleted&&(x.Status=="pending"||x.Status=="confirmed"||x.Status=="in-progress"||x.Status=="waitlisted"),ct))
            throw new ResourceFailure(409,"ACTIVE_BOOKINGS","Resolve live bookings before deactivating this branch; existing appointments will not be silently cancelled.");
        await CatalogLimits.EnsureBranch(db,organization,id,input.Active,ct);
        if(!id.HasValue){
            if(!actor.IsAdmin){var scope=await Scope(actor,organization,ct);if(!scope!.AllBranches)throw new ResourceFailure(403,"FORBIDDEN","Branch-scoped representatives cannot create branches.");var sub=await subscriptions.CurrentAsync(organization,ct)??throw new ResourceFailure(403,"SUBSCRIPTION_REQUIRED","An active subscription is required.");/* Branch capacity is enforced by CatalogLimits.EnsureBranch from the same subscription. */_=sub;}
            db.Add(b);
            b.CreatedByUserId=actor.UserId;b.CreationKey=creationKey;b.CreationHash=hash;
        }
        b.Name=Clean(input.Name,500)??throw new ResourceFailure(400,"VALIDATION_ERROR","Branch name is required.");b.Code=Clean(input.Code,100);b.Type=Clean(input.Type,200);b.City=Clean(input.City,500);b.District=Clean(input.District,500);b.Address=Clean(input.Address,2000);b.Phone=Clean(input.Phone,100);b.Email=Clean(input.Email,254);b.Description=Clean(input.Description,10000);b.Governorate=Clean(input.Governorate,500);b.GooglePlaceId=Clean(input.GooglePlaceId,500);b.Latitude=input.Latitude;b.Longitude=input.Longitude;b.Active=input.Active;
        if(b.Status=="archived"&&input.Active){b.Status="draft";b.IsPublished=false;b.BookingEnabled=false;Audit(actor,"reactivate-archived-branch-as-draft","branch",b.Id.ToString(),"Fresh publication review and booking configuration required.");}
        if(input.DetailsComplete&&new[]{b.Type,b.City,b.District,b.Address,b.Phone}.Any(string.IsNullOrWhiteSpace))throw new ResourceFailure(400,"VALIDATION_ERROR","Complete the required branch details before continuing.");
        b.DetailsComplete=input.DetailsComplete;b.UpdatedAt=DateTimeOffset.UtcNow;b.Version=Guid.NewGuid();
        if(input.Services is null||input.Services.Count>500)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid declared service list.");
        var names=input.Services.Select(s=>Clean(s,500)??throw new ResourceFailure(400,"VALIDATION_ERROR","Empty service names are not accepted.")).DistinctBy(CatalogLimits.Key).ToArray();
        if(names.Any(s=>CatalogLimits.Key(s).Length<2))throw new ResourceFailure(400,"VALIDATION_ERROR","Service names require at least two characters.");
        await CatalogLimits.LockBranch(db,b.Id,ct);
        await CatalogLimits.EnsureServices(db,b.Id,null,names,ct);
        // Archive labels; never delete or rename historical keyed rows.
        foreach(var row in b.DeclaredServices)row.IsArchived=true;
        await db.SaveChangesAsync(ct); // retire before inserts so the database limit holds at every statement
        var nextPosition=b.DeclaredServices.Select(s=>s.Position).DefaultIfEmpty(-1).Max()+1;
        foreach(var name in names){var row=b.DeclaredServices.Where(s=>CatalogLimits.Key(s.Name)==CatalogLimits.Key(name)).OrderBy(s=>s.Position).FirstOrDefault();if(row is null)b.DeclaredServices.Add(new(){BranchId=b.Id,Position=nextPosition++,Name=name});else row.IsArchived=false;}
        Audit(actor,id.HasValue?"edit-branch":"create-branch-draft","branch",b.Id.ToString());await db.SaveChangesAsync(ct);if(tx!=null)await tx.CommitAsync(ct);return Dto(b);
    }
    public async Task DeleteDraftAsync(ManagementActor actor,Guid id,Guid expected,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);var b=await db.Set<Branch>().SingleOrDefaultAsync(b=>b.Id==id&&!b.IsDeleted,ct)??throw Missing();await WriteScope(actor,b.OrganizationId,id,ct);if(b.Version!=expected)throw Conflict();
        if(b.Status!="draft")throw new ResourceFailure(409,"INVALID_TRANSITION","Only a draft can be removed through this action.");b.IsDeleted=true;b.IsPublished=false;b.Version=Guid.NewGuid();b.UpdatedAt=DateTimeOffset.UtcNow;
        await CloseHours(actor,db.Set<Branch>().Where(b=>b.Id==id).Select(b=>b.Id),"The branch draft was removed.",ct);Audit(actor,"delete-branch-draft","branch",id.ToString());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
}
