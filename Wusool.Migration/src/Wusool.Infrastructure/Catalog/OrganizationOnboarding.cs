using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Infrastructure.Catalog;
public sealed class OrganizationOnboarding(WusoolDbContext db):IOrganizationOnboarding
{
 public async Task<OrganizationOnboardingStatus?> StatusAsync(string owner,CancellationToken ct)
 {
  var value=await db.Set<Wusool.Domain.Profiles.OrganizationRegistrationRequest>().AsNoTracking()
   .Where(r=>r.UserId==owner).OrderByDescending(r=>r.RequestedAt)
   .Select(r=>new OrganizationOnboardingStatus(r.Id,r.Name,r.State,r.RequestedAt,r.OrganizationId))
   .FirstOrDefaultAsync(ct);
  if(value is null || value.State!="rejected")return value;
  var key=value.Id.ToString();
  var reason=await db.Set<Wusool.Domain.Communication.AuditEvent>().AsNoTracking()
   .Where(a=>a.ResourceType=="organization-registration" && a.ResourceId==key && a.Action=="reject-organization-registration")
   .OrderByDescending(a=>a.OccurredAt).Select(a=>a.Reason).FirstOrDefaultAsync(ct);
  return value with { RejectionReason=reason };
 }
}
