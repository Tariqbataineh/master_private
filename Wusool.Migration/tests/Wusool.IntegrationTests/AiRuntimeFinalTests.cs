using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.AI;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class AiRuntimeFinalTests
{
 [Fact] public async Task ThirteenFloorCriteria_IndependentReview_StairsAndInvalidation()
 {
  using var f=AiBookingIntegrationTests.NewFixture();var setup=await ManagementIntegrationTests.Setup(f);using var admin=setup.admin;var owner=await f.Account("Organization");var reviewer=await f.Account("Admin");using var review=f.Client();await LoginAsync(review,reviewer,"Admin");await RefreshCsrfAsync(review);var ids=await UserPortalSqlIntegrationTests.Catalog(f);
  Guid floor;Guid version;using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var row=new BranchFloor{BranchId=ids.branch,Key="test-only",Name="TEST ONLY ground"};row.DeclaredAccessibilityJson=JsonSerializer.Serialize(new FloorDeclaration(row.Id,row.Name,0,FloorAccessibilityEvidence.Keys.ToDictionary(k=>k,k=>(string?)"available"),new Dictionary<string,IReadOnlyList<Guid>>()),VisionEnvelope.Json);db.Add(row);db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=owner.Id,Action="save-floor-declarations",ResourceType="branch",ResourceId=ids.branch.ToString(),OccurredAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();floor=row.Id;version=row.Version;}
  var root=$"/api/branches/{ids.branch}/ai";var before=await admin.GetFromJsonAsync<JsonElement>(root+"/floor-evidence");Assert.Equal(13,before.GetProperty("items").GetArrayLength());Assert.All(before.GetProperty("items").EnumerateArray(),x=>Assert.Equal("requires-physical-or-administrative-verification",x.GetProperty("state").GetString()));
  foreach(var key in FloorAccessibilityEvidence.Keys){var url=root+$"/floors/{floor}/criteria/{key}/review";if(key=="staffAssistance")Assert.Equal(HttpStatusCode.BadRequest,(await AiNavigationIntegrationTests.Send(review,HttpMethod.Post,url,new{available=true,method="image-presence",reason="TEST ONLY: image cannot prove staffing",mediaIds=Array.Empty<Guid>()},version)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await AiNavigationIntegrationTests.Send(review,HttpMethod.Post,url,new{available=true,method="physical-inspection",reason="TEST ONLY explicit independent physical attestation; not real operational evidence",mediaIds=Array.Empty<Guid>()},version)).StatusCode);}
  var after=await review.GetFromJsonAsync<JsonElement>(root+"/floor-evidence");Assert.All(after.GetProperty("items").EnumerateArray(),x=>Assert.Equal("verified-by-adequate-evidence",x.GetProperty("state").GetString()));
  var contradicted=await AiNavigationIntegrationTests.Send(review,HttpMethod.Post,root+$"/floors/{floor}/criteria/stairs/review",new{available=false,method="physical-inspection",reason="TEST ONLY discrepancy",mediaIds=Array.Empty<Guid>()},version);Assert.Equal(HttpStatusCode.OK,contradicted.StatusCode);var mismatch=await review.GetFromJsonAsync<JsonElement>(root+"/floor-evidence");Assert.Contains(mismatch.GetProperty("items").EnumerateArray(),x=>x.GetProperty("state").GetString()=="contradicted");
  Assert.Equal(HttpStatusCode.OK,(await AiNavigationIntegrationTests.Send(review,HttpMethod.Post,root+$"/floors/{floor}/criteria/stairs/review",new{available=true,method="physical-inspection",reason="TEST ONLY corrected independent inspection",mediaIds=Array.Empty<Guid>()},version)).StatusCode);
  await AiNavigationIntegrationTests.Send(admin,HttpMethod.Put,"/api/admin/ai/readiness-policy",new{criteria=new[]{new{key="services",category="TEST ONLY services",weight=1}}},create:true);
  var assessment=await (await admin.PostAsJsonAsync(root+"/assessment",new{})).Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(HttpStatusCode.OK,(await AiNavigationIntegrationTests.Send(review,HttpMethod.Post,root+"/assessment/"+assessment.GetProperty("id").GetGuid()+"/publish",new{reason="TEST ONLY reviewed complete per-floor declarations"},assessment.GetProperty("version").GetGuid())).StatusCode);
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var row=await db.Set<BranchFloor>().SingleAsync(x=>x.Id==floor);row.Name+=" changed";await db.SaveChangesAsync();}Assert.Equal(HttpStatusCode.PreconditionFailed,(await AiNavigationIntegrationTests.Send(review,HttpMethod.Post,root+$"/floors/{floor}/criteria/stairs/review",new{available=true,method="physical-inspection",reason="Stale TEST",mediaIds=Array.Empty<Guid>()},version)).StatusCode);
  var stale=await review.GetFromJsonAsync<JsonElement>(root+"/floor-evidence");Assert.DoesNotContain(stale.GetProperty("items").EnumerateArray(),x=>x.GetProperty("state").GetString()=="verified-by-adequate-evidence");
 }
 [Fact] public async Task RealBrowser_WasmModelMetadataAndNavigationRazor()
 {
  using var f=new ProfileSqliteFixture(hostingPort:7268,accounts:true);var user=await f.Account();var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Wusool.slnx")))d=d.Parent;
  var start=new ProcessStartInfo("node"){WorkingDirectory=d!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/ai-runtime-final/browser.cjs");using var p=Process.Start(start)!;await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{email=user.Email,password=user.Password}));p.StandardInput.Close();var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited){p.Kill(true);await p.WaitForExitAsync();}}_=await output;_=await errors;Assert.True(p.ExitCode==0,"See sanitized ai-runtime-final browser evidence.");
 }
}
