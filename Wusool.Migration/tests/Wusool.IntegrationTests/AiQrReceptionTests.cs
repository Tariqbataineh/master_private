using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Bookings;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class AiQrReceptionTests
{
 [Fact]public async Task ActualCompanyQrVerification_Receive_Lease_AndClosure()
 {
  using var f=AiBookingIntegrationTests.NewFixture();var setup=await ManagementIntegrationTests.Setup(f);setup.admin.Dispose();var ids=(org:setup.org,branch:Guid.NewGuid(),service:Guid.NewGuid());var user=await f.Account();using var staff=f.Client();await LoginAsync(staff,setup.representative,"Organization");await RefreshCsrfAsync(staff);using var client=f.Client();await LoginAsync(client,user);await RefreshCsrfAsync(client);
  var secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();Guid bookingId;Guid version;using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();db.Add(new Wusool.Domain.Catalog.Branch{Id=ids.branch,OrganizationId=setup.org,Name="TEST-ONLY Reception",City="TEST-ONLY",Status="published",Active=true,IsPublished=true,Version=Guid.NewGuid()});db.Add(new Wusool.Domain.Catalog.TicketService{Id=ids.service,OrganizationId=setup.org,BranchId=ids.branch,Name="TEST-ONLY reception service",Version=Guid.NewGuid()});var now=DateTimeOffset.UtcNow;var b=new Booking{Id=Guid.NewGuid(),UserId=user.Id,OrganizationId=setup.org,BranchId=ids.branch,ServiceId=ids.service,CommandId=Guid.NewGuid(),RequestHash=new byte[32],Reference=Guid.NewGuid().ToString("N"),Status="confirmed",JourneyState="arrived",Version=Guid.NewGuid(),Date=DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now,"Asia/Amman").DateTime),Time="09:00",StartsAt=now,EndsAt=now.AddMinutes(30),DurationMinutes=30,Revision=1,PassHash=SHA256.HashData(Encoding.UTF8.GetBytes(secret)),ProtectedPass=scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector("Wusool.BookingPass.v1").Protect(secret)};db.Add(b);await db.SaveChangesAsync();bookingId=b.Id;version=b.Version;}
  async Task<HttpResponseMessage> Lease()=>await client.PostAsJsonAsync("/user/actions/navigation/lease",new{bookingId});Assert.Equal(HttpStatusCode.Forbidden,(await Lease()).StatusCode);
  var verify=await AiNavigationIntegrationTests.Send(staff,HttpMethod.Post,"/org/actions/visits/verify",new{bookingId,payload="WUSOOL:1:"+bookingId+":"+secret,expectedRevision=1L},version);Assert.Equal(HttpStatusCode.OK,verify.StatusCode);var verified=await verify.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(HttpStatusCode.Forbidden,(await Lease()).StatusCode);
  var received=await AiNavigationIntegrationTests.Send(staff,HttpMethod.Post,$"/org/actions/bookings/{bookingId}/journey",new{action="receive",reason="TEST ONLY received",expectedRevision=verified.GetProperty("revision").GetInt64(),timeZone="Asia/Amman"},verified.GetProperty("version").GetGuid());Assert.Equal(HttpStatusCode.OK,received.StatusCode);Assert.Equal(HttpStatusCode.OK,(await Lease()).StatusCode);
  var current=await received.Content.ReadFromJsonAsync<JsonElement>();var closed=await AiNavigationIntegrationTests.Send(staff,HttpMethod.Post,$"/org/actions/bookings/{bookingId}/journey",new{action="finish",reason="TEST ONLY service completed",expectedRevision=current.GetProperty("revision").GetInt64(),timeZone="Asia/Amman"},current.GetProperty("version").GetGuid());Assert.Equal(HttpStatusCode.OK,closed.StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await Lease()).StatusCode);
 }
}

