using Wusool.Infrastructure.Catalog;
using Wusool.Domain.Catalog;
namespace Wusool.UnitTests;
public sealed class BulkBookingPlanTests
{
 [Fact]public void ExpiredBulkSessionReturnsToTheExactAdminBranchesPageAfterPrivateLogin()
 {
  const string route="/admin/html/admin-branches.html";
  Assert.Equal(route,Wusool.Web.Configuration.ManagementLoginIntegration.Destination("Admin",route));
  Assert.NotEqual("https://evil.invalid",Wusool.Web.Configuration.ManagementLoginIntegration.Destination("Admin","https://evil.invalid"));
  Assert.NotEqual("//evil.invalid",Wusool.Web.Configuration.ManagementLoginIntegration.Destination("Admin","//evil.invalid"));
 }
 [Theory][InlineData("/api/admin/booking-activation/preview","GET","admin.read")][InlineData("/api/admin/booking-activation/apply","POST","admin.write")][InlineData("/admin/actions/admin/booking-activation/preview","GET","admin.read")][InlineData("/admin/actions/admin/booking-activation/apply","POST","admin.write")]
 public void BulkApiAndMvcAliasesUseExistingAdminPermissions(string path,string method,string permission)=>Assert.Equal(permission,Wusool.Web.Authentication.AdminPermissions.For(path,method));
 [Fact]public void ConfirmedHoursAreFiveDaysNineToFiveAndTwoClosedDays()
 {
  var p=BulkBookingActivation.ConfirmedHours();Assert.Equal(7,p.WorkingHours.Count);
  foreach(var day in new[]{"sunday","monday","tuesday","wednesday","thursday"}){Assert.True(p.WorkingHours[day].IsOpen);var period=Assert.Single(p.WorkingHours[day].Periods!);Assert.Equal("09:00",period.OpenTime);Assert.Equal("17:00",period.CloseTime);}
  Assert.False(p.WorkingHours["friday"].IsOpen);Assert.False(p.WorkingHours["saturday"].IsOpen);Assert.Empty(p.SpecialHours);Assert.Empty(p.ClosedDates);
 }
 [Theory][InlineData(null,1,0,false)][InlineData(30,null,0,false)][InlineData(30,1,null,false)][InlineData(14,1,0,false)][InlineData(30,101,0,false)][InlineData(30,1,-1,false)][InlineData(30,2,5,true)]
 public void MissingAndOutOfRangeServiceNumbersAreNeverDefaulted(int? duration,int? capacity,int? buffer,bool valid)=>Assert.Equal(valid,BulkBookingActivation.ValidNumbers(new TicketService{DurationMinutes=duration,Capacity=capacity,BufferMinutes=buffer}));
 [Fact]public void HiddenOrUnavailableServicesAreNotActivationTargets()
 {
  var s=new TicketService{Active=true,Available=true,IsPublished=true,Status="published"};Assert.True(BulkBookingActivation.IsTarget(s));s.IsPublished=false;Assert.False(BulkBookingActivation.IsTarget(s));s.IsPublished=true;s.Available=false;Assert.False(BulkBookingActivation.IsTarget(s));
 }
}
