using Microsoft.AspNetCore.Hosting;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Schema.Billing;
internal static class StripeDuplicateRelay
{
 public static async Task Run(){var config=new ConfigurationBuilder().AddUserSecrets("wusool-migration-foundation-web",reloadOnChange:true).Build();using var journal=JsonDocument.Parse(await System.IO.File.ReadAllTextAsync("artifacts/stripe-sandbox/local-setup.json"));var name=journal.RootElement.GetProperty("database").GetString()!;if(name!="Wusool_StripeSandbox_fe51d9a1af574e48a3be44bd9362d874"||config["Stripe:IsolatedDatabase"]!=name||config["Stripe:Mode"]!="Sandbox")throw new InvalidOperationException("Isolated Sandbox required.");
 async Task<string> Snapshot(){await using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer("Server=DESKTOP-D59CRII;Database="+name+";Integrated Security=True;Encrypt=True;TrustServerCertificate=True").Options);await db.Database.OpenConnectionAsync();await StripeFinalPaymentInspection.Guard((SqlConnection)db.Database.GetDbConnection(),name);var subs=await db.Set<Wusool.Domain.Billing.Subscription>().AsNoTracking().OrderBy(s=>s.Id).Select(s=>new{s.Id,s.Status,s.StartDate,s.EndDate,s.Version}).ToListAsync();var events=await db.Set<PaymentProviderEvent>().AsNoTracking().CountAsync();return JsonSerializer.Serialize(new{subs,events});}
 var builder=WebApplication.CreateBuilder();builder.Logging.ClearProviders();builder.WebHost.UseUrls("https://localhost:7169");var app=builder.Build();using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(40)};var gate=new SemaphoreSlim(1);
 app.MapPost("/payments/stripe/webhook",async (HttpRequest request)=>{await gate.WaitAsync();try{if(request.ContentLength>1000000)return Results.BadRequest();using var reader=new StreamReader(request.Body,Encoding.UTF8);var raw=await reader.ReadToEndAsync();var sig=request.Headers["Stripe-Signature"].ToString();Stripe.Event e;try{e=Stripe.EventUtility.ConstructEvent(raw,sig,config["Stripe:WebhookSecret"],300);}catch{return Results.BadRequest();}if(e.Livemode||e.Type!="checkout.session.completed"||e.Data.Object is not Stripe.Checkout.Session session||session.Id!="cs_test_a1XwzYWp2ccG6o3kcI8dKHmf3qPY1rG98yX1dqoVpJhcnyGLqX2XdxoKbq")return Results.BadRequest();
 async Task<int> Forward(){using var message=new HttpRequestMessage(HttpMethod.Post,"https://localhost:7168/payments/stripe/webhook");message.Content=new StringContent(raw,Encoding.UTF8,"application/json");message.Headers.TryAddWithoutValidation("Stripe-Signature",sig);using var response=await http.SendAsync(message);return (int)response.StatusCode;}
 var first=await Forward();var before=await Snapshot();int? duplicate=null;bool? unchanged=null;if(first==200){duplicate=await Forward();unchanged=before==await Snapshot();}await System.IO.File.WriteAllTextAsync("artifacts/stripe-sandbox/signed-webhook-duplicate.json",JsonSerializer.Serialize(new{eventId=e.Id,actualStripeSignatureVerified=true,firstStatus=first,duplicateStatus=duplicate,subscriptionAndEventCountUnchanged=unchanged,exactRawPayloadReplayedInMemory=true,secretsOrPayloadRecorded=false,originalDatabaseConnected=false},new JsonSerializerOptions{WriteIndented=true}));return Results.StatusCode(first);
 }catch{return Results.StatusCode(503);}finally{gate.Release();}});Console.WriteLine("STRIPE_SAFE_RELAY_READY: loopback HTTPS; exact signed duplicate only; no financial API calls.");await app.RunAsync();}
}
