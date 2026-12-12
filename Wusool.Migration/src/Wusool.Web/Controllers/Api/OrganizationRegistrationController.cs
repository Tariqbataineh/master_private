using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Data.Common;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Profiles;
using Wusool.Application.Catalog;
using Wusool.Domain.Profiles;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Controllers.Api;

[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OrganizationRegistrationController(IConfiguration config):ApiControllerBase
{
 private WusoolDbContext Db=>HttpContext.RequestServices.GetRequiredService<WusoolDbContext>();
 private UserManager<IdentityUser> Users=>HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
 private IRegistrationEmail Email=>HttpContext.RequestServices.GetRequiredService<IRegistrationEmail>();
 private async Task<IActionResult> Run(Func<Task<IActionResult>> action){
  if(string.IsNullOrWhiteSpace(config.GetConnectionString("Wusool")))return Problem(statusCode:503,title:"Registration storage is unavailable.");
  try{return await action();}catch(ResourceFailure e){return Problem(statusCode:e.Status,title:e.Message);}
  catch(JsonException){return BadRequest();}catch(DbUpdateConcurrencyException){return StatusCode(412);}
  catch(Exception e)when(e is DbException or DbUpdateException){return Problem(statusCode:503,title:"Registration persistence could not be confirmed. No approval or login is implied.");}
 }
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
 public sealed record Input([Required,MaxLength(200)]string OrganizationType,[Required,MaxLength(200)]string OrganizationCategory,[Required,MaxLength(500)]string OrganizationName,[Required,MaxLength(200)]string RegistrationNumber,[Required,MinLength(3),MaxLength(80)]string RepresentativeName,[Required,MaxLength(200)]string JobTitle,[Required,EmailAddress,MaxLength(254)]string Email,[Required,RegularExpression(@"^\+?[0-9 -]{7,30}$")]string PhoneNumber,[Required,MaxLength(2000)]string Address,[Required,MaxLength(1024)]string Password,[Required,MaxLength(1024)]string ConfirmPassword,bool Terms);
 [AllowAnonymous,EnableRateLimiting("user-registration"),HttpPost("/api/auth/organization-register"),RequestSizeLimit(6300000),RequestFormLimits(MultipartBodyLengthLimit=6300000)]
 public Task<IActionResult> Register(CancellationToken ct)=>Run(async()=>{
  if(!Wusool.Web.Configuration.AccountFrontend.Enabled(HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>(),config))return Problem(statusCode:503,title:"Organization registration is not enabled in this environment.");
  if(!Email.IsConfigured)return Problem(statusCode:503,title:"Email delivery is not configured; no registration was created.");
  if(!Request.HasFormContentType)return StatusCode(415);
  var form=await Request.ReadFormAsync(ct);
  if(form.Count!=1||!form.ContainsKey("details")||form["details"].Count!=1||form.Files.Count!=1||form.Files[0].Name!="document")return BadRequest();
  var input=JsonSerializer.Deserialize<Input>(form["details"].ToString(),new JsonSerializerOptions(JsonSerializerDefaults.Web));
  if(input is null||!Validator.TryValidateObject(input,new(input),[],true)||!input.Terms||input.Password!=input.ConfirmPassword||input.Password.Length<6||!input.Password.Any(char.IsUpper)||!input.Password.Any(char.IsDigit)||!input.Password.Any(c=>c is '@' or '_'))return BadRequest();
  var categories=input.OrganizationType switch{"private"=>new[]{"bank","financial-institution","approved-private-service"},"government"=>new[]{"ministry","municipality","government-department","public-service-center"},_=>Array.Empty<string>()};
  if(!categories.Contains(input.OrganizationCategory,StringComparer.Ordinal))return BadRequest();
  var file=form.Files[0];if(file.Length is <1 or >5242880)return StatusCode(413);
  var name=file.FileName;if(name.Length is <1 or >180||name.Any(c=>char.IsControl(c)||c is '/' or '\\')||name!=Path.GetFileName(name))return BadRequest();
  await using var buffer=new MemoryStream();await file.CopyToAsync(buffer,ct);var bytes=buffer.ToArray();var ext=Path.GetExtension(name).ToLowerInvariant();
  var pdf=ext==".pdf"&&file.ContentType=="application/pdf"&&bytes.AsSpan().StartsWith("%PDF-"u8)&&bytes.AsSpan().LastIndexOf("%%EOF"u8)>=0;
  var png=ext==".png"&&file.ContentType=="image/png"&&bytes.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10})&&bytes.AsSpan().LastIndexOf("IEND"u8)>=0;
  var jpg=(ext is ".jpg" or ".jpeg")&&file.ContentType=="image/jpeg"&&bytes.Length>4&&bytes[0]==255&&bytes[1]==216&&bytes[^2]==255&&bytes[^1]==217;
  if(!pdf&&!png&&!jpg)return StatusCode(415);
  var roles=HttpContext.RequestServices.GetRequiredService<RoleManager<IdentityRole>>();if(!await roles.RoleExistsAsync("User"))return Problem(statusCode:503,title:"The server User role must be provisioned before registration.");
  IdentityUser user;Guid id=Guid.NewGuid();
  await using(var tx=await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){
   // An email belongs to one account across Admin, User and Organization.
   // Also reserve legacy organization contact emails even if no Identity user exists.
   var normalizedEmail=input.Email.Trim().ToUpperInvariant();
   if(await Users.FindByEmailAsync(input.Email.Trim()) is not null
      ||await Db.Set<Organization>().AsNoTracking().AnyAsync(o=>o.ContactEmail!=null&&o.ContactEmail.ToUpper()==normalizedEmail,ct))
      return Conflict(new{code="REGISTRATION_NOT_AVAILABLE"});
   user=new(){UserName=input.Email.Trim(),Email=input.Email.Trim()};if(!(await Users.CreateAsync(user,input.Password)).Succeeded)return BadRequest();
   var consent=SHA256.HashData(await System.IO.File.ReadAllBytesAsync(Path.Combine(HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().ContentRootPath,"Views/Organization/organization-register.cshtml"),ct));
   Db.Add(new UserRegistration{UserId=user.Id,RequestedAt=DateTimeOffset.UtcNow,ConsentDocumentHash=consent,Version=Guid.NewGuid()});
   Db.Add(new OrganizationRegistrationRequest{Id=id,UserId=user.Id,OrganizationType=input.OrganizationType.Trim(),Category=input.OrganizationCategory.Trim(),Name=input.OrganizationName.Trim(),RegistrationNumber=input.RegistrationNumber.Trim(),RepresentativeName=input.RepresentativeName.Trim(),JobTitle=input.JobTitle.Trim(),Phone=input.PhoneNumber.Trim(),Address=input.Address.Trim(),DocumentName=name,DocumentMime=file.ContentType,DocumentContent=bytes,RequestedAt=DateTimeOffset.UtcNow,Version=Guid.NewGuid()});
   
   await Db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  }
  await Email.SendConfirmationAsync(user.Email!,user.Id,await Users.GenerateEmailConfirmationTokenAsync(user),ct);
  return Accepted(value:new{id,state="email-confirmation-and-admin-approval-required",delivery="accepted-by-smtp"});
 });
 [Authorize(Roles="Admin"),HttpGet("/api/admin/organization-registrations")]
 public Task<IActionResult> List(CancellationToken ct)=>Run(async()=>{
  var requests=await Db.Set<OrganizationRegistrationRequest>().AsNoTracking()
   .Where(x=>x.State=="pending"||x.State=="rejected")
   .OrderByDescending(x=>x.RequestedAt).Take(100)
   .Select(x=>new{x.Id,x.Name,x.OrganizationType,x.Category,x.RegistrationNumber,x.RepresentativeName,x.JobTitle,x.Phone,x.Address,x.State,x.RequestedAt,x.Version,x.OrganizationId,emailConfirmed=Db.Users.Any(u=>u.Id==x.UserId&&u.EmailConfirmed)})
   .ToListAsync(ct);
  var rejectedIds=requests.Where(x=>x.State=="rejected").Select(x=>x.Id.ToString()).ToList();
  var decisionEvents=await Db.Set<AuditEvent>().AsNoTracking()
   .Where(x=>x.ResourceType=="organization-registration"&&x.Action=="reject-organization-registration"&&rejectedIds.Contains(x.ResourceId))
   .Select(x=>new{x.ResourceId,x.OccurredAt}).ToListAsync(ct);
  var rejectionTimes=decisionEvents.GroupBy(x=>x.ResourceId).ToDictionary(g=>g.Key,g=>g.Max(x=>x.OccurredAt));
  var cutoff=DateTimeOffset.UtcNow.AddMinutes(-10);
  return Ok(requests.Where(x=>x.State=="pending"||(rejectionTimes.TryGetValue(x.Id.ToString(),out var time)&&time>cutoff)).ToList());
 });
 [Authorize(Roles="Admin"),HttpGet("/api/admin/organization-registrations/{id:guid}/document")]
 public Task<IActionResult> Document(Guid id,CancellationToken ct)=>Run(async()=>{
  var doc=await Db.Set<OrganizationRegistrationRequest>().AsNoTracking().Where(x=>x.Id==id).Select(x=>new{x.DocumentContent,x.DocumentName}).SingleOrDefaultAsync(ct);
  return doc is null?NotFound():File(doc.DocumentContent,"application/octet-stream",doc.DocumentName);
 });
 // Inline preview of the uploaded permit for authorized Admins only.
 // Restrict browser-renderable types to the three formats validated at registration.
 [Authorize(Roles="Admin"),HttpGet("/api/admin/organization-registrations/{id:guid}/document/preview")]
 public Task<IActionResult> PreviewDocument(Guid id,CancellationToken ct)=>Run(async()=>{
  var doc=await Db.Set<OrganizationRegistrationRequest>().AsNoTracking().Where(x=>x.Id==id)
   .Select(x=>new{x.DocumentContent,x.DocumentName,x.DocumentMime}).SingleOrDefaultAsync(ct);
  if(doc is null)return NotFound();
  var extension=Path.GetExtension(doc.DocumentName).ToLowerInvariant();
  var contentType=extension switch{
   ".pdf" when doc.DocumentMime=="application/pdf" && doc.DocumentContent.AsSpan().StartsWith("%PDF-"u8)=>"application/pdf",
   ".png" when doc.DocumentMime=="image/png" && doc.DocumentContent.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10})=>"image/png",
   ".jpg" or ".jpeg" when doc.DocumentMime=="image/jpeg" && doc.DocumentContent.Length>3 && doc.DocumentContent[0]==255 && doc.DocumentContent[1]==216=>"image/jpeg",
   _=>null
  };
  if(contentType is null)return StatusCode(415);
  Response.Headers["Cache-Control"]="no-store";
  Response.Headers["X-Content-Type-Options"]="nosniff";
  Response.Headers["Content-Disposition"]="inline";
  return File(doc.DocumentContent,contentType);
 });
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
 public sealed record Decision(Guid Version,bool Approve,[Required,MaxLength(2000)]string Reason,[Required,MaxLength(1024)]string CurrentPassword);
 [Authorize(Roles="Admin"),HttpPost("/api/admin/organization-registrations/{id:guid}/review")]
 public Task<IActionResult> Review(Guid id,Decision input,CancellationToken ct)=>Run(async()=>{
  if(input.Version==Guid.Empty)return StatusCode(428);
  // Password confirmation is scoped to this approval/rejection command only.
  // The shared Admin filter still enforces role, SQL permission and MFA-backed sign-in.
  var admin=await Users.GetUserAsync(User);
  if(admin is null||!await Users.IsInRoleAsync(admin,"Admin"))return Forbid();
  var signIns=HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>();
  var result=await signIns.CheckPasswordSignInAsync(admin,input.CurrentPassword,lockoutOnFailure:true);
  if(!result.Succeeded)return StatusCode(403,new{code="ADMIN_PASSWORD_INCORRECT",message="Admin password could not be verified."});
  await using var tx=await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var source=await Db.Set<OrganizationRegistrationRequest>().AsNoTracking().Where(x=>x.Id==id).Select(x=>new{x.Id,x.UserId,x.Name,x.OrganizationType,x.Address,x.Phone,x.State,x.Version,x.OrganizationId}).SingleOrDefaultAsync(ct);if(source is null)return NotFound();
  if(source.Version!=input.Version)return StatusCode(412);if(source.State!="pending"||source.OrganizationId is not null)return Conflict();
  // Track just the mutation fields and the original concurrency token; do not
  // read a 5 MiB evidence blob merely to decide an approval.
  var request=new OrganizationRegistrationRequest{Id=source.Id,UserId=source.UserId,State=source.State,Version=source.Version};Db.Attach(request);
  if(input.Approve){
   var user=await Users.FindByIdAsync(request.UserId);if(user is null||!user.EmailConfirmed||!await Users.IsInRoleAsync(user,"User")||(await Users.GetRolesAsync(user)).Count!=1)return Conflict(new{code="VERIFIED_USER_REQUIRED"});
   if(await Db.Set<OrganizationMembership>().AnyAsync(m=>m.UserId==user.Id&&m.Active,ct))return Conflict();
   var org=new Organization{Id=Guid.NewGuid(),Name=source.Name,Type=source.OrganizationType,Address=source.Address,ContactPhone=source.Phone,ContactEmail=user.Email,RepresentativeUserId=user.Id,CreatedByUserId=User.FindFirstValue(ClaimTypes.NameIdentifier),Status="active",ApprovalStatus="approved",Version=Guid.NewGuid()};
   Db.Add(org);request.OrganizationId=org.Id;
   // Approval admits the representative to the portal, not to paid entitlements
   // or operational permissions. Those retain the existing explicit grant paths.
   Db.Add(new OrganizationMembership{Id=Guid.NewGuid(),OrganizationId=org.Id,UserId=user.Id,MembershipRole="owner",AllBranches=true,Active=true,Version=Guid.NewGuid()});
   await Wusool.Infrastructure.Profiles.OrganizationIdentityRole.AssignAsync(Users,user);
   await HttpContext.RequestServices.GetRequiredService<Wusool.Infrastructure.Profiles.OrganizationApprovalEmail>().Queue(id,user.Id,user.Email!,ct);
  }
  request.State=input.Approve?"approved":"rejected";request.Version=Guid.NewGuid();
  Db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=User.FindFirstValue(ClaimTypes.NameIdentifier)!,Action=input.Approve?"approve-organization-registration":"reject-organization-registration",ResourceType="organization-registration",ResourceId=id.ToString(),Reason=input.Reason,OccurredAt=DateTimeOffset.UtcNow});
  await Db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{request.State,request.Version,request.OrganizationId,emailDelivery=input.Approve?"queued":"not-applicable"});
 });
}
