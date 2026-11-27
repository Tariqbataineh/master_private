using Wusool.Infrastructure.Profiles;
using Wusool.Web.Authentication;
using Wusool.Web.Configuration;
namespace Wusool.UnitTests;

public sealed class OrganizationApprovalFlowTests
{
 [Theory]
 [InlineData("Admin","Admin",true)]
 [InlineData("Admin","Organization",false)]
 [InlineData("Admin","User",false)]
 [InlineData("User","Admin",false)]
 [InlineData("Organization","Admin",false)]
 [InlineData("Organization","User",false)]
 [InlineData("User","Organization",true)] // Still requires live approved membership.
 public void AdministratorIdentityIsExclusiveToAdminPortal(string identity,string portal,bool expected)=>Assert.Equal(expected,ServerAccountContext.IdentityAllowsPortal([identity],portal));
 [Fact]public void AmbiguousRolesCannotSelectAnyPortal(){foreach(var portal in new[]{"Admin","User","Organization"}){Assert.False(ServerAccountContext.IdentityAllowsPortal(["Admin","User"],portal));Assert.False(ServerAccountContext.IdentityAllowsPortal([],portal));}}
 [Fact]public void ApprovalMessageHasRealPlanContinuationAndEscapesOrganizationName(){using var mail=OrganizationApprovalEmail.Compose("sender@example.invalid","recipient@example.invalid","<script>company & name</script>",new Uri("https://localhost:7268/"));Assert.Contains("تمت الموافقة",mail.Subject);Assert.Contains("subscription-plans.html",mail.Body);Assert.Contains("organization-login.html",mail.Body);Assert.Contains("does not activate a paid plan",mail.Body);Assert.Single(mail.To);Assert.Empty(mail.CC);Assert.Empty(mail.Bcc);var html=mail.AlternateViews.Single(v=>v.ContentType.MediaType=="text/html");using var reader=new StreamReader(html.ContentStream,leaveOpen:true);var text=reader.ReadToEnd();Assert.DoesNotContain("<script>",text);Assert.Contains("&lt;script&gt;",text);Assert.DoesNotContain("#confirm",text);}
 [Fact]public void ApprovalEventKeyIsDeterministicAndDistinct(){var id=Guid.NewGuid();Assert.Equal(OrganizationApprovalEmail.Key(id),OrganizationApprovalEmail.Key(id));Assert.NotEqual(OrganizationApprovalEmail.Key(id),OrganizationApprovalEmail.Key(Guid.NewGuid()));}
 [Fact]public void PlanContinuationStaysWithinOrganizationPortal(){const string plan="/org/html/subscription-plans.html";Assert.Equal(plan,ManagementLoginIntegration.Destination("Organization",plan));Assert.NotEqual("https://evil.invalid/",ManagementLoginIntegration.Destination("Organization","https://evil.invalid/"));Assert.NotEqual(plan,ManagementLoginIntegration.Destination("Admin",plan));}
}
