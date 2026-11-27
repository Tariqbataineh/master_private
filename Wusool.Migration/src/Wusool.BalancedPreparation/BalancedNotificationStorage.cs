using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Communication;
namespace Wusool.BalancedPreparation;

public sealed record NotificationVersion(Guid Id,Guid Version);
// Prepared Admin/User feed mutations. OrganizationNotifications/DeliveryOutbox are untouched.
public sealed class BalancedNotificationStorage(BalancedPreparationDbContext db)
{
 public async Task<NotificationRow> CreateAdminSelfAsync(ClaimsPrincipal principal,Guid command,string title,string message,CancellationToken ct)
 {
  var owner=BalancedCompatibility.Actor(principal,"Admin");
  if(command==Guid.Empty||string.IsNullOrWhiteSpace(title)||title.Length>500||string.IsNullOrWhiteSpace(message)||message.Length>10000)throw Invalid();
  title=title.Trim();message=message.Trim();
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var row=await db.Set<PersonalNotification>().SingleOrDefaultAsync(n=>n.SourceKind=="admin"&&n.Id==command,ct);
  if(row is not null)
  {if(row.RecipientUserId!=owner||row.Title!=title||row.Message!=message)throw new ResourceFailure(409,"IDEMPOTENCY_CONFLICT","Retry identifier has different contents.");}
  else
  {
   var now=DateTimeOffset.UtcNow;
   row=new(){SourceKind="admin",Id=command,RecipientUserId=owner,Title=title,Message=message,CreatedAt=now,UpdatedAt=now,Version=Guid.NewGuid()};db.Add(row);
   Audit(owner,"create-self-notification","admin-notification",command.ToString());await db.SaveChangesAsync(ct);
  }
  await tx.CommitAsync(ct);return new(row.Id,row.Title,row.Message,row.ReadAt,row.CreatedAt,row.Version,row.BookingReference,row.ResourceType,row.ResourceReference);
 }
 public async Task<int> ReadAsync(ClaimsPrincipal principal,string source,IReadOnlyList<NotificationVersion> input,CancellationToken ct)
 {
  var role=source switch{"user"=>"User","admin"=>"Admin",_=>throw Invalid()};var owner=BalancedCompatibility.Actor(principal,role);
  if(input.Count is <1 or >500||input.Any(i=>i is null)||input.Select(i=>i.Id).Distinct().Count()!=input.Count)throw Invalid();
  var versions=input.ToDictionary(i=>i.Id,i=>i.Version);var ids=versions.Keys.ToArray();
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var rows=await db.Set<PersonalNotification>().Where(n=>n.SourceKind==source&&n.RecipientUserId==owner&&ids.Contains(n.Id)).ToListAsync(ct);
  if(rows.Count!=ids.Length)throw new ResourceFailure(404,"NOT_FOUND","Notification unavailable.");
  // Check the entire batch before touching any tracked row.
  foreach(var row in rows)BalancedCompatibility.Expected(row.Version,versions[row.Id]);
  var now=DateTimeOffset.UtcNow;foreach(var row in rows)BalancedCompatibility.MarkRead(row,principal,versions[row.Id],now);
  if(source=="admin")Audit(owner,"read-notifications","identity-account",owner);
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return rows.Count;
 }
 private void Audit(string owner,string action,string type,string id)=>db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=owner,Action=action,ResourceType=type,ResourceId=id,OccurredAt=DateTimeOffset.UtcNow});
 private static ResourceFailure Invalid()=>new(400,"VALIDATION_ERROR","Invalid notification command.");
}
