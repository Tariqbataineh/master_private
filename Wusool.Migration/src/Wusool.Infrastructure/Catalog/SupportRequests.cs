using System.Data;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Communication;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Schema.Communication;

namespace Wusool.Infrastructure.Catalog;

public sealed class SupportRequests(WusoolDbContext db):ISupportRequests
{
    public async Task<SupportThread> ThreadAsync(string owner,Guid id,int page,CancellationToken ct){
        if(page<1||page>100000)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid page.");
        var request=await GetAsync(owner,id,ct)??throw new ResourceFailure(404,"NOT_FOUND","Support request not found.");
        var q=db.Set<SupportMessage>().AsNoTracking().Where(m=>m.RequestId==id&&!m.IsInternal);
        return new(request,await q.OrderBy(m=>m.SentAt).ThenBy(m=>m.Id).Skip((page-1)*50).Take(50).Select(m=>new SupportReplyData(m.Id,m.Body,m.ActorId==owner,m.SentAt)).ToListAsync(ct),await q.CountAsync(ct),page,50);
    }
    private async Task NotifyAdmins(Guid id,string title,CancellationToken ct){
        var now=DateTimeOffset.UtcNow;
        var recipients=await db.Users.AsNoTracking().Where(u=>u.EmailConfirmed&&u.TwoFactorEnabled&&(!u.LockoutEnabled||u.LockoutEnd==null||u.LockoutEnd<=now)&&!db.AccountSecurityStates.Any(s=>s.UserId==u.Id&&s.DisabledAt!=null)&&db.UserRoles.Any(ur=>ur.UserId==u.Id&&db.Roles.Any(r=>r.Id==ur.RoleId&&r.Name=="Admin"))).Select(u=>u.Id).ToListAsync(ct);
        foreach(var recipient in recipients)db.Add(new AdminNotification{RecipientId=recipient,Title=title,Message="Support request: "+id.ToString("D"),ResourceType="support-request",ResourceReference=id.ToString("D")});
    }
    public async Task<SupportData> ReplyAsync(string owner,Guid id,Guid command,Guid expected,string body,CancellationToken ct){
        if(command==Guid.Empty||expected==Guid.Empty||string.IsNullOrWhiteSpace(body)||body.Trim().Length>10000)throw new ResourceFailure(400,"VALIDATION_ERROR","A reply (1–10000 characters) and command/version are required.");
        body=body.Trim();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var row=await db.Set<SupportRequest>().SingleOrDefaultAsync(r=>r.Id==id&&r.RequesterId==owner,ct)??throw new ResourceFailure(404,"NOT_FOUND","Support request not found.");
        var prior=await db.Set<SupportMessage>().AsNoTracking().SingleOrDefaultAsync(m=>m.Id==command,ct);
        if(prior!=null){if(prior.RequestId!=id||prior.ActorId!=owner||prior.IsInternal||prior.Body!=body)throw new ResourceFailure(409,"IDEMPOTENCY_CONFLICT","Retry identifier has different contents.");await tx.CommitAsync(ct);return new(row.Id,row.Subject,row.Description,row.Status,row.CreatedAt,row.Version);}
        if(row.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Case changed; reload before replying.");
        if(row.Status=="Closed")throw new ResourceFailure(409,"CASE_CLOSED","An Admin must reopen this closed case before a follow-up.");
        if(row.Status=="Resolved"){await Wusool.Infrastructure.Administration.WorkflowContracts.Assert(db,"support",row.Status,"Open",ct);db.Add(new SupportCaseEvent{RequestId=id,ActorId=owner,FromState=row.Status,ToState="Open",Reason="Requester follow-up"});row.Status="Open";}
        db.Add(new SupportMessage{Id=command,RequestId=id,ActorId=owner,Body=body,SentAt=DateTimeOffset.UtcNow});row.Version=Guid.NewGuid();
        db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=owner,Action="support-user-follow-up",ResourceType="support-request",ResourceId=id.ToString(),OccurredAt=DateTimeOffset.UtcNow});
        await NotifyAdmins(id,"Support follow-up",ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(row.Id,row.Subject,row.Description,row.Status,row.CreatedAt,row.Version);
    }
    private static IQueryable<SupportData> Projection(IQueryable<SupportRequest> q)=>q.Select(r=>new SupportData(r.Id,r.Subject,r.Description,r.Status,r.CreatedAt,r.Version));
    public Task<SupportData?> GetAsync(string owner,Guid id,CancellationToken ct)=>Projection(db.Set<SupportRequest>().AsNoTracking().Where(r=>r.RequesterId==owner&&r.Id==id)).SingleOrDefaultAsync(ct);
    public async Task<CatalogPage<SupportData>> ListAsync(string owner,int page,int pageSize,CancellationToken ct)
    {
        var q=db.Set<SupportRequest>().AsNoTracking().Where(r=>r.RequesterId==owner);
        var count=await q.CountAsync(ct);var rows=await Projection(q.OrderByDescending(r=>r.CreatedAt).ThenBy(r=>r.Id).Skip((page-1)*pageSize).Take(pageSize)).ToListAsync(ct);
        return new(rows,count,page,pageSize);
    }
    public Task<SupportData> CreateAsync(string owner,Guid command,string subject,string description,CancellationToken ct)=>Create(owner,command,null,subject,description,ct);
    public Task<SupportData> CreateForBookingAsync(string owner,Guid command,Guid booking,string subject,string description,CancellationToken ct)=>Create(owner,command,booking,subject,description,ct);
    private async Task<SupportData> Create(string owner,Guid command,Guid? booking,string subject,string description,CancellationToken ct)
    {
        subject=subject.Trim();description=description.Trim();
        if(command==Guid.Empty||subject.Length is <1 or >120||description.Length is <1 or >4000)throw new ResourceFailure(400,"VALIDATION_ERROR","A subject (1–120) and request details (1–4000) are required.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var attribution=booking is null?null:await(from b in db.Set<Wusool.Domain.Bookings.Booking>().AsNoTracking() join branch in db.Set<Wusool.Domain.Catalog.Branch>().AsNoTracking() on b.BranchId equals branch.Id where b.Id==booking&&b.UserId==owner&&!b.IsDeleted&&!branch.IsDeleted&&b.OrganizationId==branch.OrganizationId select new{b.BranchId,b.OrganizationId}).SingleOrDefaultAsync(ct)??throw new ResourceFailure(404,"BOOKING_NOT_FOUND","Owned booking unavailable.");
        var auditReason=booking is Guid id?"booking:"+id.ToString("D"):null;
        var prior=await Projection(db.Set<SupportRequest>().AsNoTracking().Where(r=>r.RequesterId==owner&&r.CommandId==command)).SingleOrDefaultAsync(ct);
        if(prior is not null){
            if(prior.Subject!=subject||prior.Description!=description||!await db.Set<AuditEvent>().AnyAsync(a=>a.ActorId==owner&&a.ResourceType=="support-request"&&a.ResourceId==prior.Id.ToString()&&a.Action==(booking==null?"create-support-request":"create-booking-support-request")&&a.Reason==auditReason,ct))throw new ResourceFailure(409,"IDEMPOTENCY_CONFLICT","This command identifier was already used for different content.");
            await tx.CommitAsync(ct);return prior;
        }
        var r=new SupportRequest{Id=Guid.NewGuid(),RequesterId=owner,BranchId=attribution?.BranchId,OrganizationId=attribution?.OrganizationId,CommandId=command,Subject=subject,Description=description,Status="Open",CreatedAt=DateTimeOffset.UtcNow,Version=Guid.NewGuid()};
        db.Add(r);db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=owner,Action=booking==null?"create-support-request":"create-booking-support-request",Reason=auditReason,ResourceType="support-request",ResourceId=r.Id.ToString(),OccurredAt=r.CreatedAt});
        db.Add(new SupportCaseEvent{RequestId=r.Id,ActorId=owner,ToState="Open",Reason="Request submitted"});await NotifyAdmins(r.Id,"New support request",ct);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(r.Id,r.Subject,r.Description,r.Status,r.CreatedAt,r.Version);
    }
}
