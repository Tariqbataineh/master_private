using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class OrganizationVisitorCaseTests
{
 [Fact] public async Task CaseMutationsTrackOuterEntity_RejectStale_AndExcludePlatformPrivateCases()
 {
  using var f=new ProfileSqliteFixture();var d=await OrganizationRazorMvcTests.VerifyOperations(f);var visitor=await f.Account();Guid id,privateId,version;
  using(var scope=f.Factory.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
   var branchCase=new SupportRequest{Id=Guid.NewGuid(),RequesterId=visitor.Id,OrganizationId=d.organization,BranchId=d.branch,Subject="TEST-ONLY branch case",Description="Isolated fixture",Status="Open",CommandId=Guid.NewGuid(),CreatedAt=DateTimeOffset.UtcNow,Version=Guid.NewGuid()};
   var platformCase=new SupportRequest{Id=Guid.NewGuid(),RequesterId=visitor.Id,OrganizationId=d.organization,Subject="TEST-ONLY private platform support",Description="Never shared with organization",Status="Open",CommandId=Guid.NewGuid(),CreatedAt=DateTimeOffset.UtcNow,Version=Guid.NewGuid()};
   db.AddRange(branchCase,platformCase);await db.SaveChangesAsync();id=branchCase.Id;privateId=platformCase.Id;version=branchCase.Version;
  }
  using var c=f.Client();await LoginAsync(c,d.representative,"Organization");await RefreshCsrfAsync(c);var root=$"/org/actions/organizations/me/visitor-cases/{id}";
  var body=new{status="in-progress",reply=(string?)null};var saved=await OrganizationRazorMvcTests.Post(c,root+"/save",body,OrganizationAuthoringTests.Tag(version));Assert.Equal(HttpStatusCode.OK,saved.StatusCode);
  var read=await c.GetFromJsonAsync<JsonElement>(root);Assert.Equal("in-progress",read.GetProperty("status").GetString());Assert.NotEqual(version,read.GetProperty("version").GetGuid());
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await OrganizationRazorMvcTests.Post(c,root+"/save",body,OrganizationAuthoringTests.Tag(version))).StatusCode);
  Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync($"/org/actions/organizations/me/visitor-cases/{privateId}")).StatusCode);
  using var final=f.Factory.Services.CreateScope();Assert.Equal("In Progress",(await final.ServiceProvider.GetRequiredService<WusoolDbContext>().Set<SupportRequest>().AsNoTracking().SingleAsync(x=>x.Id==id)).Status);
 }
}

