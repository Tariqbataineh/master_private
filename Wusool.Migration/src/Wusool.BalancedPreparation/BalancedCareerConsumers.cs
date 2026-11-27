using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Profiles;
using Wusool.Domain.Schema.Recruitment;
using Microsoft.AspNetCore.Identity;
namespace Wusool.BalancedPreparation;

public sealed record AdminProfileSummary(string Name,string? City);
public sealed record AdminAccountRow(string Id,string? Email,bool EmailConfirmed,bool Locked,string? Version,AdminProfileSummary? Profile,int SupportCount,int ReviewCount,string?[] Roles);
// The two remaining SQL consumers of the legacy Career navigation, prepared without
// changing their controllers. Authorization happens before the query is exposed.
public sealed class BalancedCareerConsumers(BalancedPreparationDbContext db)
{
 public IQueryable<AdminAccountRow> Accounts(ClaimsPrincipal principal,int page=1)
 {
  _=BalancedCompatibility.Actor(principal,"Admin");BalancedCompatibility.Page(page,100);var now=DateTimeOffset.UtcNow;
  return db.Users.AsNoTracking().OrderBy(u=>u.Id).Skip((page-1)*100).Take(100).Select(u=>new AdminAccountRow(u.Id,u.Email,u.EmailConfirmed,u.LockoutEnabled&&u.LockoutEnd!=null&&u.LockoutEnd>now,u.ConcurrencyStamp,
   db.Set<UserProfile>().Where(p=>p.UserId==u.Id).Select(p=>new AdminProfileSummary(p.Name,p.CareerCity)).FirstOrDefault(),
   db.Set<Wusool.Domain.Communication.SupportRequest>().Count(s=>s.RequesterId==u.Id),db.Set<Wusool.Domain.Schema.Reviews.VisitReview>().Count(r=>r.UserId==u.Id&&!r.IsDeleted),
   (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==u.Id select r.Name).ToArray()));
 }
 public async Task<UserProfile> ApplicationProfileAsync(ClaimsPrincipal principal,Guid expected,CancellationToken ct)
 {
  var owner=BalancedCompatibility.Actor(principal,"User");
  var row=await db.Set<UserProfile>().AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==owner,ct)??throw new ResourceFailure(409,"PROFILE_REQUIRED","Complete your profile first.");
  if(row.Version!=expected)throw new ResourceFailure(412,"PROFILE_CHANGED","Profile changed after preview.");
  row.Career.UserId=row.UserId;return row;
 }
 // Caller still verifies vacancy/seat/consent/Identity/CV ownership under the existing
 // serializable application transaction. This helper does not create an application.
 public static void CopyCareer(UserProfile profile,ApplicationProfileSnapshot snapshot)
 {
  snapshot.City=profile.CareerCity;snapshot.EducationLevel=profile.CareerEducationLevel;snapshot.University=profile.CareerUniversity;snapshot.Major=profile.CareerMajor;
  snapshot.GraduationYear=profile.CareerGraduationYear;snapshot.Gpa=profile.CareerGpa;snapshot.EmploymentStatus=profile.CareerEmploymentStatus;
  snapshot.YearsExperience=profile.CareerYearsExperience;snapshot.Skills=profile.CareerSkills;snapshot.LinkedInUrl=profile.CareerLinkedinUrl;
  snapshot.PortfolioUrl=profile.CareerPortfolioUrl;snapshot.ProfessionalSummary=profile.CareerProfessionalSummary;
 }
}
