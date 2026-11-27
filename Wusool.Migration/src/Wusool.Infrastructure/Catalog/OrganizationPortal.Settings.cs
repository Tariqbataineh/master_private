using System.Data;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Catalog;
namespace Wusool.Infrastructure.Catalog;
public sealed partial class OrganizationPortal
{
 static Guid SettingsVersion(Guid org,Guid? legal)=>new(SHA256.HashData(org.ToByteArray().Concat((legal??Guid.Empty).ToByteArray()).ToArray()).AsSpan(0,16));
 async Task Owner(string owner,MembershipContext c,CancellationToken ct){if(c.MembershipRole!="owner"||!c.AllBranches||!await db.Set<Organization>().AnyAsync(o=>o.Id==c.OrganizationId&&o.RepresentativeUserId==owner,ct))throw new ResourceFailure(403,"OWNER_REQUIRED","Only the verified primary representative can edit organization contact details.");}
 public async Task<object> SettingsAsync(string owner,CancellationToken ct){var c=await Context(owner,ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var org=await db.Set<Organization>().AsNoTracking().Where(o=>o.Id==c.OrganizationId).Select(o=>new{o.Id,o.Name,o.Type,email=o.ContactEmail,phone=o.ContactPhone,o.Address,o.Website,description=o.PublicDescription,o.Version,o.RepresentativeUserId}).SingleAsync(ct);var legal=await db.OrganizationLegalProfiles.AsNoTracking().Where(l=>l.OrganizationId==c.OrganizationId).Select(l=>new{l.RegistrationNumber,name=l.RepresentativeName,position=l.RepresentativeJobTitle,email=l.ContactEmail,phone=l.ContactPhone,l.Version}).SingleOrDefaultAsync(ct);await tx.CommitAsync(ct);return new{organization=org,representative=legal,canEdit=c.MembershipRole=="owner"&&c.AllBranches&&org.RepresentativeUserId==owner,version=SettingsVersion(org.Version,legal?.Version)};}
 static string? ContactText(string? value,int maximum){value=value?.Trim();if(value?.Length>maximum||value?.Any(c=>char.IsControl(c)&&c is not('\r' or '\n' or '\t'))==true)throw Invalid("Contact field exceeds supported storage limits.");return string.IsNullOrEmpty(value)?null:value;}
 static void Email(string? value){if(!string.IsNullOrEmpty(value)&&!new EmailAddressAttribute().IsValid(value))throw Invalid("Invalid business contact email.");}
 public async Task<object> SaveSettingsAsync(string owner,Guid expected,OrganizationSettingsInput input,CancellationToken ct){var c=await Context(owner,ct);await Owner(owner,c,ct);if((input.Contact is null)==(input.Representative is null))throw Invalid("Supply exactly one contact group.");await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){
 var org=await db.Set<Organization>().SingleAsync(o=>o.Id==c.OrganizationId,ct);var legal=await db.OrganizationLegalProfiles.SingleOrDefaultAsync(l=>l.OrganizationId==c.OrganizationId,ct);if(SettingsVersion(org.Version,legal?.Version)!=expected)throw new ResourceFailure(412,"CONFLICT","Contact details changed; reload.");
 if(input.Contact is {} x){Email(x.Email);if(!string.IsNullOrWhiteSpace(x.Website)&&(!Uri.TryCreate(x.Website,UriKind.Absolute,out var url)||url.Scheme is not("https" or "http")))throw Invalid("Website must use HTTP or HTTPS.");org.ContactEmail=ContactText(x.Email,254);org.ContactPhone=ContactText(x.Phone,100);org.Address=ContactText(x.Address,2000);org.Website=ContactText(x.Website,2048);org.PublicDescription=ContactText(x.Description,10000);org.Version=Guid.NewGuid();}
 else if(input.Representative is {} r){Email(r.Email);if(legal is null){legal=new(){OrganizationId=c.OrganizationId};db.Add(legal);}legal.RepresentativeName=ContactText(r.Name,500);legal.RepresentativeJobTitle=ContactText(r.Position,500);legal.ContactEmail=ContactText(r.Email,500);legal.ContactPhone=ContactText(r.Phone,500);}
 Audit(owner,"update-organization-contact","organization",org.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
 return await SettingsAsync(owner,ct);
 }
}
