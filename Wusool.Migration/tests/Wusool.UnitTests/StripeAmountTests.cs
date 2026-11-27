using Wusool.Infrastructure.Payments;
using Wusool.Application.Catalog;
namespace Wusool.UnitTests;
public sealed class StripeAmountTests
{
 [Theory][InlineData("USD",10.25,1025)][InlineData("JOD",10.25,10250)][InlineData("JPY",10,10)]public void UsesExactMinorUnits(string currency,decimal amount,long expected)=>Assert.Equal(expected,StripeBilling.MinorUnits(amount,currency));
 [Theory][InlineData("USD",0)][InlineData("USD",-1)][InlineData("USD",1.001)][InlineData("JOD",1.001)][InlineData("JPY",1.1)][InlineData("UNKNOWN",10)]public void InvalidPricesFailWithoutRounding(string currency,decimal amount)=>Assert.Throws<ResourceFailure>(()=>StripeBilling.MinorUnits(amount,currency));
}
