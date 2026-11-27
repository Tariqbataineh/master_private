using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Application.Catalog;
using Wusool.Application.Bookings;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Catalog;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class OrganizationServiceConfigurationTests
{
 [Fact]public async Task BilingualServicesAndOwnHours_Persist_ConstrainSlots_AndFlagExistingVisits()
 {using var f=new ProfileSqliteFixture();var data=await OrganizationRazorMvcTests.VerifyOperations(f);await OrganizationCompletionTests.Verify(f,data);await Verify(f,data);}
 internal static async Task Verify(ProfileSqliteFixture f,(Guid branch,Guid organization,TestAccount representative) data)
 {
  using var c=f.Client();await LoginAsync(c,data.representative,"Organization");await RefreshCsrfAsync(c);Guid serviceId;string owner;string date;
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();serviceId=await db.Set<TicketService>().Where(s=>s.BranchId==data.branch).Select(s=>s.Id).SingleAsync();var booking=await db.Set<Wusool.Domain.Bookings.Booking>().AsNoTracking().SingleAsync(b=>b.BranchId==data.branch);owner=booking.UserId;date=booking.Date.ToString("yyyy-MM-dd");}
  var get=await c.GetAsync($"/org/actions/branches/{data.branch}/ticket-services?manage=true");Assert.Equal(HttpStatusCode.OK,get.StatusCode);var tag=get.Headers.ETag!.Tag;
  object Input(bool closed)=>new{items=new[]{new TicketServiceEdit(serviceId,"TEST-ONLY canonical","TEST-ONLY description",null,"TEST-ONLY",[],30,10,0,true,true,true,"published",null,"unknown",null,null,null){NameEn="TEST-ONLY English",NameAr="اختبار مؤقت",DescriptionEn="Temporary software test",DescriptionAr="اختبار برمجي مؤقت",Hours=new(null,[],closed?[date]:[])}}};
  var save=await OrganizationRazorMvcTests.Post(c,$"/org/actions/branches/{data.branch}/ticket-services/save",Input(true),tag);Assert.Equal(HttpStatusCode.OK,save.StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await OrganizationRazorMvcTests.Post(c,$"/org/actions/branches/{data.branch}/ticket-services/save",Input(false),tag)).StatusCode);
  var body=await save.Content.ReadFromJsonAsync<JsonElement>();var service=body.GetProperty("items")[0];Assert.Equal("TEST-ONLY English",service.GetProperty("nameEn").GetString());Assert.Equal("اختبار مؤقت",service.GetProperty("nameAr").GetString());Assert.Contains(date,service.GetProperty("hours").GetProperty("closedDates").EnumerateArray().Select(x=>x.GetString()));
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.True((await db.Set<Wusool.Domain.Bookings.Booking>().AsNoTracking().SingleAsync(b=>b.BranchId==data.branch)).ScheduleConflict);var available=await scope.ServiceProvider.GetRequiredService<IBookings>().AvailabilityAsync(owner,data.branch,serviceId,date,false,default);Assert.Equal(0,JsonSerializer.SerializeToElement(available).GetProperty("slots").GetArrayLength());}
  var restored=await OrganizationRazorMvcTests.Post(c,$"/org/actions/branches/{data.branch}/ticket-services/save",Input(false),save.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,restored.StatusCode);
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.False((await db.Set<Wusool.Domain.Bookings.Booking>().AsNoTracking().SingleAsync(b=>b.BranchId==data.branch)).ScheduleConflict);f.Queries.Reset();await scope.ServiceProvider.GetRequiredService<ITicketServices>().ReadAsync(new(data.representative.Id,false),data.branch,false,default);Assert.InRange(f.Queries.Commands.Count,1,25);Assert.Empty(db.ChangeTracker.Entries());}
 }
}
