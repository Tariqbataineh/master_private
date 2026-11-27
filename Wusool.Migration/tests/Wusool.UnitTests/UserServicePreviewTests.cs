using Wusool.Web.Configuration;
namespace Wusool.UnitTests;
public sealed class UserServicePreviewTests
{
 [Fact] public void TransportIsInstalledOnlyOnPreview_BeforeDeferredModuleExecution()
 {
  const string document="<html><head></head><body><script type=\"module\" src=\"/migration/frontend/portal/service-preview.js\"></script></body></html>";
  var enabled=UserPortalFrontend.Document(document,"/user/html/service-preview.html");
  Assert.True(enabled.IndexOf("/assets/api-config.js",StringComparison.Ordinal)<enabled.IndexOf("/assets/http-client.js",StringComparison.Ordinal));
  Assert.True(enabled.IndexOf("/assets/http-client.js",StringComparison.Ordinal)<enabled.IndexOf("/migration/frontend/portal/service-preview.js",StringComparison.Ordinal));
  Assert.DoesNotContain("/assets/http-client.js",UserPortalFrontend.Document(document,"/user/html/my-reviews.html"));
  Assert.DoesNotContain("services/local.js",enabled);
 }
 [Fact]public void ReviewDocument_DoesNotPublishExampleMeasurementsBeforeSqlLoads()
 {
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;Assert.NotNull(root);
  var original=File.ReadAllText(Path.Combine(root.FullName,"tests/Fixtures/LegacyHtml/User/community-reviews.html"));Assert.Contains("92%",original);
  var response=UserPortalFrontend.Document(original,"/user/html/community-reviews.html");
  foreach(var number in new[]{"4.6","4.8","4.7","4.5","92%"})Assert.DoesNotContain("<strong>"+number+"</strong>",response);
  Assert.DoesNotContain("rating-progress-96",response);Assert.DoesNotContain("user-place-details.html?id=1",response);Assert.Contains("No accessibility certification loaded",response);
 }}

