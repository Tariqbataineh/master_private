using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

[Collection("WusoolCrossRoleSqlSerial")]
public sealed class ManagementIntegrationTests
{
    private sealed class ControlledClock(DateTimeOffset now):TimeProvider {public DateTimeOffset Current=now;public override DateTimeOffset GetUtcNow()=>Current;}
    [Fact]
    public async Task BookingRoundTrip_UsesRealRelationalOwnership_Capacity_Idempotency_Csrf_AndSingleUsePass()
    {
        var clock=new ControlledClock(DateTimeOffset.UtcNow);using var sqlFixture=CrossRoleSqlFixture.Create(customize:s=>s.AddSingleton<TimeProvider>(clock));var f=sqlFixture.Fixture;var setup=await Setup(f);using var admin=setup.admin;using var org=f.Client();await LoginAsync(org,setup.representative,"Organization");await RefreshCsrfAsync(org);
        var created=await Send(org,HttpMethod.Post,"/api/organizations/me/branches",BranchBody(),create:true);var branch=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var week=new Dictionary<string,object>();foreach(var day in new[]{"sunday","monday","tuesday","wednesday","thursday","friday","saturday"})week[day]=new{isOpen=true,openTime="00:00",closeTime="23:59",periods=(object?)null};
        var hours=await Send(org,HttpMethod.Put,$"/api/branches/{branch}/hours",new{schedule=new{workingHours=week,specialHours=Array.Empty<object>(),closedDates=Array.Empty<string>()},hoursRevision=0,pendingRevision=(long?)null,reason=(string?)null},created.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,hours.StatusCode);
        var config=await org.GetAsync($"/api/branches/{branch}/ticket-services?manage=true");var saved=await Send(org,HttpMethod.Put,$"/api/branches/{branch}/ticket-services",new{items=new[]{Ticket(capacity:1)}},config.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,saved.StatusCode);var service=(await saved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items")[0].GetProperty("id").GetGuid();
        using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var b=await db.Set<Branch>().SingleAsync(b=>b.Id==branch);b.Status="published";b.IsPublished=true;await db.SaveChangesAsync();}
        // Pick tomorrow at noon, then move the test clock into the source's departure window.
        var wall=TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.Current,"Asia/Amman").Date.AddDays(1).AddHours(12);var date=wall.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);var input=new{branchId=branch,serviceId=service,date,time="12:00",requiresAssistant=false,purpose="Verified isolated appointment",guidanceMethod=(string?)null,timeZone="Asia/Amman"};
        var visitor=await f.Account();using var user=f.Client();await LoginAsync(user,visitor);var key=Guid.NewGuid();
        async Task<HttpResponseMessage> Book(HttpClient c,object body,Guid retry){using var r=new HttpRequestMessage(HttpMethod.Post,"/api/bookings"){Content=JsonContent.Create(body)};r.Headers.Add("Idempotency-Key",retry.ToString());return await c.SendAsync(r);}
        Assert.Equal(HttpStatusCode.BadRequest,(await Book(user,input,key)).StatusCode);await RefreshCsrfAsync(user);var booking=await Book(user,input,key);Assert.Equal(HttpStatusCode.Created,booking.StatusCode);var initial=await booking.Content.ReadFromJsonAsync<JsonElement>();var id=initial.GetProperty("id").GetGuid();Assert.Equal(visitor.Id,initial.GetProperty("userId").GetString());Assert.DoesNotContain("passHash",await booking.Content.ReadAsStringAsync());Assert.DoesNotContain("protectedPass",await booking.Content.ReadAsStringAsync());
        Assert.Equal(id,(await(await Book(user,input,key)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());Assert.Equal(HttpStatusCode.Conflict,(await Book(user,input,Guid.NewGuid())).StatusCode);
        var other=await f.Account();using var stranger=f.Client();await LoginAsync(stranger,other);Assert.Equal(HttpStatusCode.NotFound,(await stranger.GetAsync("/api/bookings/"+id)).StatusCode);
        await RefreshCsrfAsync(stranger);Assert.Equal(HttpStatusCode.Conflict,(await Book(stranger,input,Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await user.GetAsync($"/api/bookings/{id}/pass")).StatusCode);
        async Task<HttpResponseMessage> Action(HttpClient c,string action){var current=await c.GetAsync("/api/bookings/"+id);var row=await current.Content.ReadFromJsonAsync<JsonElement>();return await Send(c,HttpMethod.Post,$"/api/bookings/{id}/journey",new{action,reason="Isolated workflow verification",expectedRevision=row.GetProperty("revision").GetInt64(),timeZone="Asia/Amman"},current.Headers.ETag!.Tag);}
        Assert.Equal(HttpStatusCode.Conflict,(await Action(user,"approve")).StatusCode);Assert.Equal(HttpStatusCode.OK,(await Action(org,"approve")).StatusCode);
        var initialHours=await admin.GetAsync($"/api/branches/{branch}/hours");var initialHoursRow=await initialHours.Content.ReadFromJsonAsync<JsonElement>();
        var closedWeek=new Dictionary<string,object>();foreach(var day in week.Keys)closedWeek[day]=new{isOpen=false,openTime="",closeTime="",periods=(object?)null};
        var closed=await Send(admin,HttpMethod.Put,$"/api/branches/{branch}/hours",new{schedule=new{workingHours=closedWeek,specialHours=Array.Empty<object>(),closedDates=Array.Empty<string>()},hoursRevision=initialHoursRow.GetProperty("hoursRevision").GetInt64(),pendingRevision=(long?)null,reason="Explicit temporary operating-hours change"},initialHours.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,closed.StatusCode);
        var conflict=await user.GetFromJsonAsync<JsonElement>("/api/bookings/"+id);Assert.True(conflict.GetProperty("scheduleConflict").GetBoolean());Assert.Equal("confirmed",conflict.GetProperty("status").GetString());
        var closedRow=(await closed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("view");var restored=await Send(admin,HttpMethod.Put,$"/api/branches/{branch}/hours",new{schedule=new{workingHours=week,specialHours=Array.Empty<object>(),closedDates=Array.Empty<string>()},hoursRevision=closedRow.GetProperty("hoursRevision").GetInt64(),pendingRevision=(long?)null,reason="Operating hours restored"},'"'+closedRow.GetProperty("version").GetGuid().ToString("N")+'"');Assert.Equal(HttpStatusCode.OK,restored.StatusCode);Assert.False((await user.GetFromJsonAsync<JsonElement>("/api/bookings/"+id)).GetProperty("scheduleConflict").GetBoolean());
        var confirmed=await org.GetAsync("/api/bookings/"+id);var confirmedRow=await confirmed.Content.ReadFromJsonAsync<JsonElement>();
        var proposed=await Send(org,HttpMethod.Patch,$"/api/bookings/{id}/appointment",new{branchId=branch,serviceId=service,date,time="13:00",requiresAssistant=false,reason="Visitor consent required",expectedRevision=confirmedRow.GetProperty("revision").GetInt64(),timeZone="Asia/Amman"},confirmed.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,proposed.StatusCode);var proposal=await proposed.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal("12:00",proposal.GetProperty("time").GetString());Assert.Equal("13:00",proposal.GetProperty("appointmentProposal").GetProperty("time").GetString());
        var accepted=await Send(user,HttpMethod.Post,$"/api/bookings/{id}/appointment/response",new{accept=true,reason="",expectedRevision=proposal.GetProperty("revision").GetInt64()},proposed.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,accepted.StatusCode);Assert.Equal("13:00",(await accepted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("time").GetString());
        clock.Current=Wusool.Infrastructure.Catalog.Bookings.Appointment(date,"13:00").AddMinutes(-30);Assert.Equal(HttpStatusCode.OK,(await Action(user,"depart")).StatusCode);Assert.Equal(HttpStatusCode.OK,(await Action(user,"arrive")).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Action(org,"receive")).StatusCode);
        var pass=await user.GetFromJsonAsync<JsonElement>($"/api/bookings/{id}/pass");var before=await org.GetAsync("/api/bookings/"+id);var state=await before.Content.ReadFromJsonAsync<JsonElement>();var verification=new{bookingId=id,payload=pass.GetProperty("payload").GetString(),expectedRevision=state.GetProperty("revision").GetInt64()};Assert.Equal(HttpStatusCode.OK,(await Send(org,HttpMethod.Post,"/api/visits/verify",verification,before.Headers.ETag!.Tag)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Send(org,HttpMethod.Post,"/api/visits/verify",verification,before.Headers.ETag.Tag)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await Action(org,"receive")).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await user.GetAsync($"/api/bookings/{id}/pass")).StatusCode);Assert.Equal(HttpStatusCode.OK,(await Action(org,"finish")).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Action(user,"cancel")).StatusCode);
        var history=await user.GetFromJsonAsync<JsonElement>($"/api/bookings/{id}/history");Assert.Equal(11,history.GetProperty("items").GetArrayLength());Assert.DoesNotContain("actorId",history.ToString());
        using var check=f.Factory.Services.CreateScope();var dbCheck=check.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(1,await dbCheck.Set<Wusool.Domain.Bookings.Booking>().CountAsync());Assert.Equal(11,await dbCheck.Set<Wusool.Domain.Bookings.BookingEvent>().CountAsync());
        dbCheck.ChangeTracker.Clear();f.Queries.Reset();var query=check.ServiceProvider.GetRequiredService<Wusool.Application.Bookings.IBookings>();var listing=await query.ListAsync(new(visitor.Id,"User"),1,50,default);Assert.Single(listing.Items);Assert.InRange(f.Queries.Commands.Count,2,3);Assert.Empty(dbCheck.ChangeTracker.Entries());
    }
    [Fact]
    public async Task OrganizationNotices_AreServerGenerated_Scoped_CsrfProtected_AndVersioned()
    {
        using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var setup=await Setup(f);using var admin=setup.admin;using var c=f.Client();await LoginAsync(c,setup.representative,"Organization");
        const string path="/api/organizations/me/notifications";
        var list=(await c.GetFromJsonAsync<JsonElement>(path)).GetProperty("items");Assert.Single(list.EnumerateArray());var item=list[0];Assert.Equal("Application decision",item.GetProperty("title").GetString());Assert.False(item.GetProperty("isRead").GetBoolean());
        var change=new{changes=new[]{new{id=item.GetProperty("id").GetGuid(),version=item.GetProperty("version").GetGuid(),action="read"}}};
        Assert.Equal(HttpStatusCode.BadRequest,(await Send(c,HttpMethod.Post,path+"/actions",change)).StatusCode);await RefreshCsrfAsync(c);
        Assert.Equal(HttpStatusCode.OK,(await Send(c,HttpMethod.Post,path+"/actions",change)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Send(c,HttpMethod.Post,path+"/actions",change)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Send(c,HttpMethod.Post,path+"/actions",new{changes=new[]{new{id=Guid.NewGuid(),version=Guid.NewGuid(),action="archive"}}})).StatusCode);
        var current=(await c.GetFromJsonAsync<JsonElement>(path)).GetProperty("items")[0];Assert.True(current.GetProperty("isRead").GetBoolean());
        Assert.Equal(HttpStatusCode.OK,(await Send(c,HttpMethod.Post,path+"/actions",new{changes=new[]{new{id=current.GetProperty("id").GetGuid(),version=current.GetProperty("version").GetGuid(),action="archive"}}})).StatusCode);
        Assert.Empty((await c.GetFromJsonAsync<JsonElement>(path)).GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden,(await admin.GetAsync(path)).StatusCode);
        using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.True((await db.Set<Wusool.Domain.Communication.OrganizationNotification>().SingleAsync()).IsDeleted);
    }
    private static object OrganizationBody(string name="Organization contract")=>new{name,type="Other",email="contact@example.invalid",phone="0790000000",city="Amman",address="Verified test address",website=(string?)null,notes=(string?)null,publicDescription=(string?)null,governorate=(string?)null,googlePlaceId=(string?)null,latitude=(decimal?)null,longitude=(decimal?)null};
    private static object BranchBody(string name="Branch contract")=>new{name,code=(string?)null,type="Service Branch",city="Amman",district="District",address="Test address",phone="+962 6 0000000",email=(string?)null,description=(string?)null,governorate=(string?)null,googlePlaceId=(string?)null,latitude=(decimal?)null,longitude=(decimal?)null,active=true,detailsComplete=true,services=new[]{"Declared service"}};
    private static async Task<HttpResponseMessage> Send(HttpClient c,HttpMethod method,string path,object? body=null,string? tag=null,bool create=false,Guid? key=null)
    {using var r=new HttpRequestMessage(method,path);if(body is not null)r.Content=JsonContent.Create(body);if(tag is not null)r.Headers.TryAddWithoutValidation("If-Match",tag);if(create){r.Headers.TryAddWithoutValidation("If-None-Match","*");r.Headers.TryAddWithoutValidation("Idempotency-Key",(key??Guid.NewGuid()).ToString());}return await c.SendAsync(r);}
    internal static async Task<(HttpClient admin,Guid org,TestAccount representative)> Setup(ProfileSqliteFixture f)
    {
        var a=await f.Account("Admin");var user=await f.Account(confirmed:true);await f.Account("Organization");/* operator-provisioned role */var c=f.Client();
        var adminKey=await P0SecurityIntegrationTests.EnableMfa(f,a);
        await P0SecurityIntegrationTests.Grant(f,"admin.read","admin.write","security.accounts.read","security.accounts.manage");
        await P0SecurityIntegrationTests.LoginMfa(c,a,adminKey);await P0SecurityIntegrationTests.StepUp(c,a,adminKey);
        var created=await Send(c,HttpMethod.Post,"/api/admin/organizations",OrganizationBody(),create:true);Assert.Equal(HttpStatusCode.Created,created.StatusCode);var org=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var review=await Send(c,HttpMethod.Post,$"/api/admin/organizations/{org}/review",new{status="active",approvalStatus="approved",reason="Isolated test review"},created.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,review.StatusCode);
        var grant=new{reason="Isolated entitlement test",startDate=DateTimeOffset.UtcNow.AddHours(-1),endDate=DateTimeOffset.UtcNow.AddDays(1),nonExpiring=false,entitlements=new{branches=2,organizationUsers=2,aiAnalysesPerMonth=0,serviceManagement=true,bookingManagement=true,queueManagement=true,accessibilityEvidence=true,reporting=true,auditHistory=true}};
        Assert.Equal(HttpStatusCode.Created,(await Send(c,HttpMethod.Post,$"/api/organizations/{org}/enterprise-grant",grant,create:true)).StatusCode);
        var membership=new{accountId=user.Id,branchIds=(Guid[]?)null,permissions=new{serviceManagement=true,bookingManagement=true,queueManagement=true,accessibilityEvidence=true,reporting=true,auditHistory=true},reason="Explicit isolated representative assignment",primary=true};
        var assigned=await Send(c,HttpMethod.Post,$"/api/organizations/{org}/representatives",membership,create:true);Assert.True(assigned.StatusCode==HttpStatusCode.Created,await assigned.Content.ReadAsStringAsync());return(c,org,user);
    }
    [Fact]
    public async Task OrganizationPortal_RequiresLiveMembership_AndCannotElevateToAdmin()
    {
        using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var setup=await Setup(f);using var admin=setup.admin;using var c=f.Client();
        Assert.Equal(HttpStatusCode.OK,(await LoginAsync(c,setup.representative,"Organization")).StatusCode);
        var me=await c.GetFromJsonAsync<JsonElement>("/api/auth/me");Assert.Equal("Organization",me.GetProperty("role").GetString());Assert.Equal(setup.representative.Id,me.GetProperty("id").GetString());
        Assert.Equal(setup.org,(await c.GetFromJsonAsync<JsonElement>("/api/organizations/me")).GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/api/admin/organizations")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await LoginAsync(c,setup.representative,"Admin")).StatusCode);
        var member=(await admin.GetFromJsonAsync<JsonElement>($"/api/organizations/{setup.org}/representatives")).GetProperty("items")[0];
        var token='"'+member.GetProperty("version").GetGuid().ToString("N")+'"';
        Assert.Equal(HttpStatusCode.NoContent,(await Send(admin,HttpMethod.Post,$"/api/organizations/{setup.org}/representatives/{member.GetProperty("id").GetGuid()}/revoke",new{value="Isolated revocation"},token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/auth/me")).StatusCode);
        using var personal=f.Client();Assert.Equal(HttpStatusCode.OK,(await LoginAsync(personal,setup.representative)).StatusCode);
    }
    [Fact]
    public async Task BranchCommands_EnforceScope_Concurrency_Csrf_AndCreationIdempotency()
    {
        using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var setup=await Setup(f);using var admin=setup.admin;using var c=f.Client();await LoginAsync(c,setup.representative,"Organization");
        Assert.Equal(HttpStatusCode.BadRequest,(await Send(c,HttpMethod.Post,"/api/organizations/me/branches",BranchBody(),create:true)).StatusCode);await RefreshCsrfAsync(c);
        var key=Guid.NewGuid();var first=await Send(c,HttpMethod.Post,"/api/organizations/me/branches",BranchBody(),create:true,key:key);Assert.Equal(HttpStatusCode.Created,first.StatusCode);var id=(await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var replay=await Send(c,HttpMethod.Post,"/api/organizations/me/branches",BranchBody(),create:true,key:key);Assert.Equal(id,(await replay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Conflict,(await Send(c,HttpMethod.Post,"/api/organizations/me/branches",BranchBody("Different contents"),create:true,key:key)).StatusCode);
        var updated=await Send(c,HttpMethod.Put,"/api/branches/"+id,BranchBody("Updated branch"),first.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,updated.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Send(c,HttpMethod.Put,"/api/branches/"+id,BranchBody("Stale"),first.Headers.ETag.Tag)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync("/api/branches/"+Guid.NewGuid())).StatusCode);
        using var personal=f.Client();await LoginAsync(personal,setup.representative);Assert.Equal(HttpStatusCode.Forbidden,(await personal.GetAsync("/api/branches/"+id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,(await Send(c,HttpMethod.Delete,"/api/branches/"+id,tag:updated.Headers.ETag!.Tag)).StatusCode);
    }
    private static object Schedule(bool overlap=false)
    {
        var week=new Dictionary<string,object>();foreach(var day in new[]{"sunday","monday","tuesday","wednesday","thursday","friday","saturday"})week[day]=new{isOpen=day=="sunday",openTime=day=="sunday"?"09:00":"",closeTime=day=="sunday"?"16:00":"",periods=day=="sunday"&&overlap?new[]{new{openTime="09:00",closeTime="13:00"},new{openTime="12:00",closeTime="16:00"}}:null};
        return new{workingHours=week,specialHours=Array.Empty<object>(),closedDates=Array.Empty<string>()};
    }
    [Fact]
    public async Task InitialHours_UseNormalizedRelations_AndNeverAutoApproveLiveChanges()
    {
        using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var setup=await Setup(f);using var admin=setup.admin;using var c=f.Client();await LoginAsync(c,setup.representative,"Organization");await RefreshCsrfAsync(c);
        var created=await Send(c,HttpMethod.Post,"/api/organizations/me/branches",BranchBody(),create:true);var id=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();var url=$"/api/branches/{id}/hours";
        var missing=await c.GetAsync(url);Assert.False((await missing.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("hasSchedule").GetBoolean());
        var invalid=new{schedule=Schedule(true),hoursRevision=0,pendingRevision=(long?)null,reason=(string?)null};Assert.Equal(HttpStatusCode.BadRequest,(await Send(c,HttpMethod.Put,url,invalid,missing.Headers.ETag!.Tag)).StatusCode);
        var save=await Send(c,HttpMethod.Put,url,new{schedule=Schedule(),hoursRevision=0,pendingRevision=(long?)null,reason=(string?)null},missing.Headers.ETag.Tag);Assert.Equal(HttpStatusCode.OK,save.StatusCode);
        var view=(await save.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("view");Assert.True(view.GetProperty("hasSchedule").GetBoolean());Assert.Equal(1,view.GetProperty("hoursRevision").GetInt64());
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Send(c,HttpMethod.Put,url,new{schedule=Schedule(),hoursRevision=0,pendingRevision=(long?)null,reason=(string?)null},missing.Headers.ETag.Tag)).StatusCode);
        using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(1,await db.Set<OperatingSchedule>().CountAsync());Assert.Equal(7,await db.Set<WeeklyHours>().CountAsync());Assert.Equal(1,await db.Set<OperatingPeriod>().CountAsync());
        db.ChangeTracker.Clear();f.Queries.Reset();var service=scope.ServiceProvider.GetRequiredService<Wusool.Application.Catalog.IBranchHours>();await service.GetAsync(new(setup.representative.Id,false),id,default);Assert.Empty(db.ChangeTracker.Entries());Assert.InRange(f.Queries.Commands.Count,1,15);
    }
    [Theory]
    [InlineData("/org/html/branches.html","/org/html/organization-login.html")]
    [InlineData("/admin/html/admin-organizations.html","/admin/html/admin-login.html")]
    public async Task ManagementPages_ChallengeTheExactPortal_WithSafeReturnTo(string path,string login)
    {
        using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;using var c=f.Client();var response=await c.GetAsync(path+"?id=one&returnTo=https://external.invalid");Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.StartsWith(login+"?returnTo=",response.Headers.Location!.OriginalString);Assert.Contains(Uri.EscapeDataString(path+"?id=one&returnTo=https://external.invalid"),response.Headers.Location.OriginalString);
    }
    private static object Ticket(Guid? id=null,int duration=30,int capacity=2)=>new{id,name="Actual configured service",description="Isolated service configuration",category=(string?)null,instructions="Bring the required document",requiredDocuments=new[]{"Required document"},durationMinutes=(int?)duration,capacity=(int?)capacity,bufferMinutes=(int?)5,active=true,available=true,isPublished=true,status="published",sourceUrl=(string?)null,verificationStatus="unknown",verifiedAt=(DateTimeOffset?)null,fee=(decimal?)null,currency=(string?)null};
    [Fact]
    public async Task TicketServices_ValidateAtomicReplacement_AndPublishOnlyEligibleBranchData()
    {
        using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var setup=await Setup(f);using var admin=setup.admin;using var c=f.Client();await LoginAsync(c,setup.representative,"Organization");await RefreshCsrfAsync(c);
        var create=await Send(c,HttpMethod.Post,"/api/organizations/me/branches",BranchBody(),create:true);var id=(await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();var path=$"/api/branches/{id}/ticket-services";
        var before=await c.GetAsync(path+"?manage=true");Assert.Equal(HttpStatusCode.OK,before.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Send(c,HttpMethod.Put,path,new{items=new[]{Ticket(duration:14)}},before.Headers.ETag!.Tag)).StatusCode);
        var saved=await Send(c,HttpMethod.Put,path,new{items=new[]{Ticket()}},before.Headers.ETag.Tag);Assert.Equal(HttpStatusCode.OK,saved.StatusCode);var item=(await saved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items")[0];var service=item.GetProperty("id").GetGuid();Assert.False(item.GetProperty("operationalPolicyOfficial").GetBoolean());Assert.False(item.GetProperty("bookingEligible").GetBoolean());
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Send(c,HttpMethod.Put,path,new{items=new[]{Ticket(service)}},before.Headers.ETag.Tag)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Send(c,HttpMethod.Put,path,new{items=new[]{Ticket(Guid.NewGuid())}},saved.Headers.ETag!.Tag)).StatusCode);
        using var anonymous=f.Client();Assert.Equal(HttpStatusCode.NotFound,(await anonymous.GetAsync(path+"?published=true")).StatusCode);Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync(path+"?manage=true")).StatusCode);
        using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var b=await db.Set<Branch>().SingleAsync(b=>b.Id==id);b.Status="published";b.IsPublished=true;await db.SaveChangesAsync();}
        var published=await anonymous.GetFromJsonAsync<JsonElement>(path+"?published=true");Assert.Equal(1,published.GetProperty("items").GetArrayLength());Assert.Equal("HOURS_UNAVAILABLE",published.GetProperty("items")[0].GetProperty("unbookableReason").GetString());
        var removed=await Send(c,HttpMethod.Put,path,new{items=Array.Empty<object>()},saved.Headers.ETag.Tag);Assert.Equal(HttpStatusCode.OK,removed.StatusCode);
        using var check=f.Factory.Services.CreateScope();var stored=await check.ServiceProvider.GetRequiredService<WusoolDbContext>().Set<TicketService>().SingleAsync();Assert.True(stored.IsRemoved);Assert.False(stored.Active);
    }
    [Fact]
    public async Task PublishedHours_StayUnchangedUntilReview_ThenApplyAtomicallyWithRealBookingImpact()
    {
        using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var setup=await Setup(f);using var admin=setup.admin;using var c=f.Client();await LoginAsync(c,setup.representative,"Organization");await RefreshCsrfAsync(c);
        var created=await Send(c,HttpMethod.Post,"/api/organizations/me/branches",BranchBody(),create:true);var id=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();var path=$"/api/branches/{id}/hours";
        var first=await Send(c,HttpMethod.Put,path,new{schedule=Schedule(),hoursRevision=0,pendingRevision=(long?)null,reason=(string?)null},created.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,first.StatusCode);
        using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var b=await db.Set<Branch>().SingleAsync(b=>b.Id==id);b.Status="published";b.IsPublished=true;b.ApprovedAt=DateTimeOffset.UtcNow;b.Version=Guid.NewGuid();await db.SaveChangesAsync();}
        var read=await c.GetAsync(path);var schedule=JsonNode.Parse(JsonSerializer.Serialize(Schedule()))!;schedule["workingHours"]!["sunday"]!["closeTime"]="17:00";
        var proposed=await Send(c,HttpMethod.Put,path,new{schedule,hoursRevision=1,pendingRevision=(long?)null,reason="Actual proposed change"},read.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,proposed.StatusCode);var result=await proposed.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal("pending",result.GetProperty("status").GetString());Assert.False(result.GetProperty("applied").GetBoolean());var view=result.GetProperty("view");Assert.Equal("16:00",view.GetProperty("schedule").GetProperty("workingHours").GetProperty("sunday").GetProperty("closeTime").GetString());
        var pending=view.GetProperty("pending");var request=pending.GetProperty("id").GetGuid();var tag='"'+pending.GetProperty("version").GetGuid().ToString("N")+'"';
        Assert.Equal(HttpStatusCode.OK,(await Send(admin,HttpMethod.Post,$"/api/hours-change-requests/{request}/decision",new{decision="approved",reason="Reviewed schedule with real booking impact"},tag)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Send(admin,HttpMethod.Post,$"/api/hours-change-requests/{request}/decision",new{decision="rejected",reason="Stale decision test"},tag)).StatusCode);
        var unchanged=await c.GetFromJsonAsync<JsonElement>(path);Assert.Equal(2,unchanged.GetProperty("hoursRevision").GetInt64());Assert.Equal("17:00",unchanged.GetProperty("schedule").GetProperty("workingHours").GetProperty("sunday").GetProperty("closeTime").GetString());Assert.Equal(JsonValueKind.Null,unchanged.GetProperty("pending").ValueKind);
    }
    [Fact]
    public async Task AdministrativeSetup_UsesBatchedSafeDtos_AndHasNoDefaultProvisioningHandlers()
    {
        using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var setup=await Setup(f);using var admin=setup.admin;
        var accounts=await admin.GetFromJsonAsync<JsonElement>("/api/admin/assignable-accounts");var user=Assert.Single(accounts.GetProperty("items").EnumerateArray());Assert.Equal(setup.representative.Id,user.GetProperty("id").GetString());Assert.Equal(new[]{"email","id","name","role"},user.EnumerateObject().Select(p=>p.Name).Order().ToArray());
        Assert.Equal(1,(await admin.GetFromJsonAsync<JsonElement>("/api/admin/memberships")).GetProperty("total").GetInt32());Assert.Equal(1,(await admin.GetFromJsonAsync<JsonElement>("/api/admin/subscriptions")).GetProperty("total").GetInt32());
        var page=await admin.GetAsync("/admin/html/account-data-review.html");Assert.Equal(HttpStatusCode.OK,page.StatusCode);var html=await page.Content.ReadAsStringAsync();Assert.DoesNotContain("assets/services/local.js",html);Assert.Contains("/migration/management/account-data-review.js",html);Assert.DoesNotContain("saved by accounts in this browser",html);
        var adapter=await admin.GetStringAsync("/migration/management/account-data-review.js");Assert.Contains("b.disabled=true",adapter);Assert.DoesNotContain("exceed the new limit of 12",adapter);
    }
    [Theory]
    [InlineData("/org/html/organization-login.html","Organization")]
    [InlineData("/admin/html/admin-login.html","Admin")]
    public async Task ManagementLoginGate_SubstitutesOnlyTheServerAdapter_WhenExplicitlyEnabled(string path,string role)
    {
        using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;using var gated=f.Factory.WithWebHostBuilder(b=>{b.UseEnvironment("Development");b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{["ManagementLoginIntegration:Enabled"]="true",["VisitorLoginIntegration:DataProtectionKeyPath"]=""}));});
        using var c=gated.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
        var response=await c.GetAsync(path+"?returnTo=https://external.invalid");Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=await response.Content.ReadAsStringAsync();Assert.Contains("/migration/management-login/login.js",html);Assert.Contains("content=\""+role+"\"",html);Assert.DoesNotContain("assets/app-services.js",html);Assert.DoesNotContain("assets/storage-adapter.js",html);Assert.DoesNotContain("content=\"https://external.invalid",html);Assert.True(response.Headers.CacheControl?.NoStore);
    }
    [Fact]
    public void ManagementLoginGate_FailsStartupOutsideDevelopment()
    {
        using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;using var production=f.Factory.WithWebHostBuilder(b=>{b.UseEnvironment("Production");b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{["ManagementLoginIntegration:Enabled"]="true"}));});
        Assert.NotNull(Record.Exception(()=>{_ = production.Services;}));
    }
}
