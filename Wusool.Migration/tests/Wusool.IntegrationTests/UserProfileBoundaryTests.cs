using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

public sealed class UserProfileBoundaryTests
{
    [Fact]
    public async Task ActiveFieldBoundariesAndCreationPreconditionsAreEnforcedWithoutInventedCareerEnums()
    {
        using var f=new ProfileSqliteFixture();var account=await f.Account();using var c=f.Client();await LoginAsync(c,account);await RefreshCsrfAsync(c);
        Assert.Equal((HttpStatusCode)428,(await c.PostAsJsonAsync("/api/users/me/profile",UserProfileTests.Payload())).StatusCode);
        var first=await UserProfileTests.Save(c,UserProfileTests.Payload());var tag=first.Headers.ETag!.Tag;
        foreach(var body in new object[]{new{name=new string('a',81)},new{name=" \t "},new{phone=new string('1',26)},new{career=new{professionalSummary=new string('x',4001)}}})
            Assert.Equal(HttpStatusCode.BadRequest,(await UserProfileTests.Save(c,body,false,tag)).StatusCode);
        var boundary=await UserProfileTests.Save(c,new{name=new string('a',80),phone="12345678",career=new{professionalSummary=new string('x',4000),graduationYear="not a numeric field"}},false,tag);
        Assert.Equal(HttpStatusCode.OK,boundary.StatusCode);
    }
    [Fact]
    public async Task CvCannotSubmitOwnerMetadataAndEmptyFileDoesNotMutateProfile()
    {
        using var f=new ProfileSqliteFixture();var account=await f.Account();using var c=f.Client();await LoginAsync(c,account);await RefreshCsrfAsync(c);var first=await UserProfileTests.Save(c,UserProfileTests.Payload());var tag=first.Headers.ETag!.Tag;
        using var form=new MultipartFormDataContent();var bytes=new ByteArrayContent(UserProfileTests.Pdf());bytes.Headers.ContentType=new("application/pdf");form.Add(bytes,"file","cv.pdf");form.Add(new StringContent("another-user"),"userId");using var request=new HttpRequestMessage(HttpMethod.Put,"/api/users/me/profile/cv"){Content=form};request.Headers.TryAddWithoutValidation("If-Match",tag);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.SendAsync(request)).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await UserProfileTests.Upload(c,tag,[])).StatusCode);Assert.Empty(Directory.GetFiles(f.Root));
        using var scope=f.Factory.Services.CreateScope();Assert.Equal(0,await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().UserCvDocuments.CountAsync());Assert.Equal(tag,(await c.GetAsync("/api/users/me/profile")).Headers.ETag!.Tag);
    }
}
