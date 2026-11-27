using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Billing;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Controllers.Billing;
namespace Wusool.ContractTests;
public sealed class StripeContracts
{
 [Fact]public void BillingModel_HasDurableUniqueReferencesAndNoCascadeDeletes(){using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer().Options);var entity=db.Model.FindEntityType(typeof(StripeCheckoutAttempt))!;Assert.Equal("StripeCheckoutAttempts",entity.GetTableName());Assert.True(entity.FindProperty(nameof(StripeCheckoutAttempt.Version))!.IsConcurrencyToken);Assert.Contains(entity.GetIndexes(),i=>i.IsUnique&&i.Properties.Single().Name==nameof(StripeCheckoutAttempt.SessionId));Assert.Contains(entity.GetIndexes(),i=>i.IsUnique&&i.Properties.Single().Name==nameof(StripeCheckoutAttempt.PaymentIntentId));Assert.All(entity.GetForeignKeys(),fk=>Assert.Equal(DeleteBehavior.NoAction,fk.DeleteBehavior));}
 [Fact]public void CheckoutAndVerification_OrganizationOnlyCsrf_WebhookSignatureBoundary(){var type=typeof(OrganizationStripeController);Assert.Contains(type.GetCustomAttributes(typeof(AuthorizeAttribute),true).Cast<AuthorizeAttribute>(),a=>a.Roles=="Organization");foreach(var name in new[]{"Checkout","Verify"})Assert.NotEmpty(type.GetMethod(name)!.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute),true));var webhook=type.GetMethod("Webhook")!;Assert.NotEmpty(webhook.GetCustomAttributes(typeof(AllowAnonymousAttribute),true));Assert.NotEmpty(webhook.GetCustomAttributes(typeof(IgnoreAntiforgeryTokenAttribute),true));}
}
