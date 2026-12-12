using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Stripe;
using Wusool.Application.Billing;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Billing;
using Wusool.Domain.Billing;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;
using Subscription=Wusool.Domain.Billing.Subscription;
using Invoice=Wusool.Domain.Schema.Billing.Invoice;
namespace Wusool.Infrastructure.Payments;

public sealed class StripeBilling(WusoolDbContext db,IOrganizationAccess access,StripeSandboxSettings settings,IStripeSandboxGateway gateway,IStripeBillingDatabaseGuard database):IStripeBilling
{
 const string Provider="StripeSandbox";
 // A checkout whose Stripe session was never recorded (provider error or lost response) can never be
 // paid after the session lifetime (ExpiresAt = CreatedAt + 1h). Close it like an expired session so
 // the organization is not blocked from purchasing again. Caller holds the billing lock/transaction.
 async Task ExpireAbandonedAsync(Guid org,CancellationToken ct,Guid? paymentId=null){var cutoff=DateTimeOffset.UtcNow.AddMinutes(-65);
  var stale=await(from p in db.Set<PaymentTransaction>() join a in db.Set<StripeCheckoutAttempt>() on p.Id equals a.PaymentId join i in db.Set<Invoice>() on p.InvoiceId equals i.Id
   where i.OrganizationId==org&&(paymentId==null||p.Id==paymentId)&&p.Provider==Provider&&p.State=="pending"&&a.SessionId==null&&a.CreatedAt<cutoff select new{p,i,a}).ToListAsync(ct);
  if(stale.Count==0)return;var now=DateTimeOffset.UtcNow;
  foreach(var x in stale){x.p.State="expired";x.p.UpdatedAt=now;x.p.Version=Guid.NewGuid();x.i.State="expired";x.i.UpdatedAt=now;x.i.Version=Guid.NewGuid();x.a.Version=Guid.NewGuid();
   var sub=await db.Set<Subscription>().SingleOrDefaultAsync(s=>s.Id==x.i.SubscriptionId&&s.Status=="awaiting-payment",ct);if(sub is not null){sub.Status="cancelled";sub.UpdatedAt=now;sub.Version=Guid.NewGuid();}}
  await db.SaveChangesAsync(ct);}
 /// <summary>
 /// Lets the organization switch to another sandbox provider (CliQ) while a Stripe checkout is still unpaid.
 /// A checkout is released only when Stripe confirms the session can no longer be paid; a paid or
 /// unconfirmable session is left untouched. Returns false when an unpaid Stripe checkout could not be released.
 /// </summary>
 public async Task<bool> ReleaseUnpaidCheckoutsAsync(Guid org,CancellationToken ct){
  var pending=await(from p in db.Set<PaymentTransaction>().AsNoTracking() join a in db.Set<StripeCheckoutAttempt>().AsNoTracking() on p.Id equals a.PaymentId join i in db.Set<Invoice>().AsNoTracking() on p.InvoiceId equals i.Id
   where i.OrganizationId==org&&p.Provider==Provider&&p.State=="pending" select new{p.Id,a.SessionId}).ToListAsync(ct);
  foreach(var x in pending){
   if(x.SessionId is not null){
    StripeSessionSnapshot session;
    try{settings.Require();session=await gateway.RetrieveAsync(x.SessionId,ct);
     if(session.Status=="complete"||session.PaymentStatus is "paid" or "no_payment_required")return false; // Paid: reconcile, never cancel.
     if(session.Status=="open")session=await gateway.ExpireAsync(x.SessionId,ct);}
    catch(Exception e)when(e is ResourceFailure or Stripe.StripeException or HttpRequestException or NotSupportedException or TaskCanceledException){return false;}
    if(session.Status!="expired")return false;
   }
   await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await BillingLock(org,ct);
   var row=await db.Set<PaymentTransaction>().SingleAsync(p=>p.Id==x.Id,ct);if(row.State!="pending"){await tx.CommitAsync(ct);continue;}
   var invoice=await db.Set<Invoice>().SingleAsync(i=>i.Id==row.InvoiceId,ct);var now=DateTimeOffset.UtcNow;
   row.State="expired";row.UpdatedAt=now;row.Version=Guid.NewGuid();invoice.State="expired";invoice.UpdatedAt=now;invoice.Version=Guid.NewGuid();
   var sub=await db.Set<Subscription>().SingleOrDefaultAsync(s=>s.Id==invoice.SubscriptionId&&s.Status=="awaiting-payment",ct);if(sub is not null){sub.Status="cancelled";sub.UpdatedAt=now;sub.Version=Guid.NewGuid();}
   await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  }
  return true;
 }
 async Task BillingLock(Guid org,CancellationToken ct){if(db.Database.IsSqlServer()){var resource="Wusool:StripeBilling:"+org.ToString("N");await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result=sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @result<0 THROW 51000, 'PAYMENT_LOCK_UNAVAILABLE', 1;",ct);}}
 static ResourceFailure Invalid(string code,string message,int status=409)=>new(status,code,message);
 async Task<MembershipContext> Owner(string user,CancellationToken ct){database.Require();var c=await access.ContextAsync(user,ct);if(c is null||c.MembershipRole!="owner"||!c.AllBranches||c.OrganizationStatus!="active"||c.ApprovalStatus!="approved"||!await db.Set<Organization>().AsNoTracking().AnyAsync(o=>o.Id==c.OrganizationId&&o.RepresentativeUserId==user&&!o.IsDeleted,ct))throw Invalid("BILLING_AUTHORITY_REQUIRED","Only the verified primary organization representative may purchase a subscription.",403);return c;}
 public static long MinorUnits(decimal amount,string currency){var factor=currency.ToUpperInvariant() switch{"USD" or "EUR" or "GBP"=>100m,"JOD" or "KWD" or "BHD" or "OMR" or "TND"=>1000m,"JPY"=>1m,_=>throw Invalid("UNSUPPORTED_CURRENCY","Currency requires an explicit Stripe minor-unit mapping.",400)};var value=amount*factor;if(value<=0||value!=decimal.Truncate(value)||value>99999999||factor==1000&&value%10!=0)throw Invalid("INVALID_AMOUNT","The configured price cannot be represented safely in Stripe minor units.",400);return checked((long)value);}
 internal static int Months(string cycle)=>cycle.ToLowerInvariant() switch{"monthly"=>1,"annual" or "annually" or "yearly"=>12,_=>throw Invalid("UNSUPPORTED_BILLING_CYCLE","Only explicitly configured monthly/yearly fixed terms are supported; automatic renewal is not enabled.",400)};
 internal static SubscriptionEntitlements Entitlements(IReadOnlyList<PlanEntitlement> rows,Guid id){var known=new[]{"branches","organizationUsers","aiAnalysesPerMonth","serviceManagement","bookingManagement","queueManagement","accessibilityEvidence","reporting","auditHistory"};if(rows.Any(r=>!known.Contains(r.Code))||rows.GroupBy(r=>r.Code).Any(g=>g.Count()!=1))throw Invalid("PLAN_ENTITLEMENTS_INVALID","Plan entitlements are ambiguous.");int Limit(string key,int min){var r=rows.SingleOrDefault(r=>r.Code==key);if(r is null||!r.Enabled||r.Limit is null||r.Limit<min||r.Limit>int.MaxValue)throw Invalid("PLAN_ENTITLEMENTS_INVALID","Explicit plan limits are required.");return(int)r.Limit;}bool Flag(string key){var r=rows.SingleOrDefault(r=>r.Code==key)??throw Invalid("PLAN_ENTITLEMENTS_INVALID","Explicit feature entitlements are required.");return r.Enabled;}return new(){SubscriptionId=id,Branches=Limit("branches",1),OrganizationUsers=Limit("organizationUsers",1),AiAnalysesPerMonth=Limit("aiAnalysesPerMonth",0),ServiceManagement=Flag("serviceManagement"),BookingManagement=Flag("bookingManagement"),QueueManagement=Flag("queueManagement"),AccessibilityEvidence=Flag("accessibilityEvidence"),Reporting=Flag("reporting"),AuditHistory=Flag("auditHistory")};}
 public async Task<object> OptionsAsync(string user,CancellationToken ct){var c=await Owner(user,ct);var now=DateTimeOffset.UtcNow;var plans=await db.Set<SubscriptionPlan>().AsNoTracking().Where(p=>p.Enabled).OrderBy(p=>p.Name).Select(p=>new{p.Id,p.Code,p.Name,p.Description}).ToListAsync(ct);var ids=plans.Select(p=>p.Id).ToArray();var prices=await db.Set<PlanPrice>().AsNoTracking().Where(p=>ids.Contains(p.PlanId)&&(p.ValidFrom==null||p.ValidFrom<=now)&&(p.ValidTo==null||p.ValidTo>now)).Select(p=>new{p.Id,p.PlanId,p.Amount,p.Currency,p.BillingCycle}).ToListAsync(ct);var payments=await(from p in db.Set<PaymentTransaction>().AsNoTracking() join i in db.Set<Invoice>().AsNoTracking() on p.InvoiceId equals i.Id where i.OrganizationId==c.OrganizationId&&(p.Provider==Provider||p.Provider==CliqSandboxBilling.Provider) orderby p.CreatedAt descending select new{p.Id,p.State,p.Amount,p.Currency,i.Number,p.CreatedAt,provider=p.Provider==Provider?"stripe":"cliq",canCancel=p.State=="pending"&&(i.Number.StartsWith(BranchAddOns.StripePrefix)||i.Number.StartsWith(BranchAddOns.CliqPrefix)&&p.ProviderReference==null&&p.CreatedAt<=now.AddMinutes(-CliqSandboxBilling.AbandonAfterMinutes)),cancelEligibleAt=p.Provider==CliqSandboxBilling.Provider&&p.State=="pending"&&p.ProviderReference==null&&i.Number.StartsWith(BranchAddOns.CliqPrefix)?(DateTimeOffset?)p.CreatedAt.AddMinutes(CliqSandboxBilling.AbandonAfterMinutes):null,priceId=db.Set<StripeCheckoutAttempt>().Where(a=>a.PaymentId==p.Id).Select(a=>(Guid?)a.PlanPriceId).SingleOrDefault(),addOn=i.Number.StartsWith(BranchAddOns.StripePrefix)||i.Number.StartsWith(BranchAddOns.CliqPrefix),branches=db.Set<InvoiceLine>().Where(l=>l.InvoiceId==i.Id&&l.Position==1).Select(l=>(int?)l.Quantity).SingleOrDefault()}).Take(50).ToListAsync(ct);var activeSubscription=await db.Set<Subscription>().AsNoTracking().Where(x=>x.OrganizationId==c.OrganizationId&&(x.Origin=="stripe-sandbox"||x.Origin=="cliq-sandbox")&&x.Status=="active"&&x.EndDate>now).OrderByDescending(x=>x.EndDate).Select(x=>new{id=x.Id,origin=x.Origin,startDate=x.StartDate,endDate=x.EndDate,branches=x.Entitlements.Branches,planName=db.Set<SubscriptionPlan>().Where(pl=>pl.Id==x.PlanId).Select(pl=>pl.Name).FirstOrDefault(),planCode=db.Set<SubscriptionPlan>().Where(pl=>pl.Id==x.PlanId).Select(pl=>pl.Code).FirstOrDefault(),usedBranches=db.Set<Branch>().Count(b=>b.OrganizationId==x.OrganizationId&&b.Active&&!b.IsDeleted)}).FirstOrDefaultAsync(ct);var features=await db.Set<PlanEntitlement>().AsNoTracking().Where(e=>ids.Contains(e.PlanId)).Select(e=>new{e.PlanId,e.Code,e.Enabled,e.Limit}).ToListAsync(ct);var cardCharge=settings.Ready?settings.ChargeFor(1m,"JOD"):("JOD",1m);return new{enabled=settings.Ready,mode="Sandbox",serverTime=now,plans,prices,payments,activeSubscription,features,cardCharge=new{currency=cardCharge.Item1,rate=cardCharge.Item2},automaticRenewal=false};}
 public Task<StripeCheckoutLink> CheckoutAsync(string user,Guid priceId,Guid command,CancellationToken ct)=>CheckoutForBranchesAsync(user,priceId,command,1,ct);
 public async Task<StripeCheckoutLink> CheckoutForBranchesAsync(string user,Guid priceId,Guid command,int branches,CancellationToken ct){if(branches<1||branches>100)throw Invalid("INVALID_BRANCH_COUNT","Choose between 1 and 100 branches.",400);settings.Require();var c=await Owner(user,ct);if(command==Guid.Empty)throw Invalid("COMMAND_REQUIRED","A checkout command identifier is required.",400);
  await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){await BillingLock(c.OrganizationId,ct);
   await ExpireAbandonedAsync(c.OrganizationId,ct);
   var existing=await db.Set<PaymentTransaction>().SingleOrDefaultAsync(p=>p.Id==command,ct);
   if(existing is not null){var old=await db.Set<Invoice>().AsNoTracking().SingleAsync(i=>i.Id==existing.InvoiceId,ct);var a=await db.Set<StripeCheckoutAttempt>().AsNoTracking().SingleOrDefaultAsync(a=>a.PaymentId==command,ct);if(old.OrganizationId!=c.OrganizationId)throw Invalid("FORBIDDEN","Checkout command is not authorized for this organization.",403);if(existing.Provider!=Provider||a?.PlanPriceId!=priceId)throw Invalid("COMMAND_CONFLICT","Checkout command belongs to another request.");var oldQuantity=await db.Set<InvoiceLine>().AsNoTracking().Where(l=>l.InvoiceId==old.Id&&l.Position==1).Select(l=>l.Quantity).SingleAsync(ct);if(oldQuantity!=branches)throw Invalid("COMMAND_CONFLICT","The original checkout has a different branch count.");}
   else{
    var now=DateTimeOffset.UtcNow;var price=await db.Set<PlanPrice>().AsNoTracking().SingleOrDefaultAsync(p=>p.Id==priceId&&(p.ValidFrom==null||p.ValidFrom<=now)&&(p.ValidTo==null||p.ValidTo>now),ct)??throw Invalid("PRICE_UNAVAILABLE","The selected price is unavailable.",404);var plan=await db.Set<SubscriptionPlan>().AsNoTracking().SingleOrDefaultAsync(p=>p.Id==price.PlanId&&p.Enabled,ct)??throw Invalid("PLAN_UNAVAILABLE","Plan unavailable.",404);var months=Months(price.BillingCycle);var expectedCode=branches==1?"wusool-branches-starter":branches<=5?"wusool-branches-business":"wusool-branches-enterprise";if(plan.Code!=expectedCode||price.Currency!="JOD"||(months==1&&price.Amount!=75m)||(months==12&&price.Amount!=810m))throw Invalid("DYNAMIC_PLAN_INVALID","Select the matching branch plan at the configured price.",400);var total=checked(price.Amount*branches);_=MinorUnits(total,price.Currency);
    if(await db.Set<Subscription>().AnyAsync(s=>s.OrganizationId==c.OrganizationId&&(s.Origin=="stripe-sandbox"||s.Origin=="cliq-sandbox")&&(s.Status=="awaiting-payment"||s.Status=="active"&&s.EndDate>now),ct))throw Invalid("SUBSCRIPTION_IN_PROGRESS","Reconcile the existing checkout or subscription before purchasing another term.");
    var sub=new Subscription{Id=Guid.NewGuid(),OrganizationId=c.OrganizationId,PlanId=plan.Id,Origin="stripe-sandbox",Status="awaiting-payment",StartDate=now,EndDate=now.AddMonths(months),NonExpiring=false,UpdatedAt=now,Version=Guid.NewGuid()};sub.Entitlements=Entitlements(await db.Set<PlanEntitlement>().AsNoTracking().Where(e=>e.PlanId==plan.Id).ToListAsync(ct),sub.Id);sub.Entitlements.Branches=branches;
    var invoice=new Invoice{OrganizationId=c.OrganizationId,SubscriptionId=sub.Id,Number="STRIPE-SANDBOX-"+command.ToString("N"),Currency=price.Currency.ToUpperInvariant(),Total=total,State="pending",IssuedAt=now,CreatedAt=now,UpdatedAt=now};
    db.Add(sub);db.Add(invoice);db.Add(new InvoiceLine{InvoiceId=invoice.Id,Position=1,Description=plan.Name+" / "+branches+" branches",Quantity=branches,UnitAmount=price.Amount,Total=total,CreatedAt=now,UpdatedAt=now});db.Add(new PaymentTransaction{Id=command,InvoiceId=invoice.Id,Provider=Provider,IdempotencyKey="wusool-stripe-"+command.ToString("N"),Currency=invoice.Currency,Amount=invoice.Total,State="pending",CreatedAt=now,UpdatedAt=now});db.Add(new StripeCheckoutAttempt{PaymentId=command,PlanPriceId=price.Id,PeriodMonths=months,ReturnOrigin=settings.Origin,CreatedAt=now});await db.SaveChangesAsync(ct);
   }await tx.CommitAsync(ct);
  }
  return await OpenSessionAsync(command,ct);
 }
 async Task<StripeCheckoutLink> OpenSessionAsync(Guid command,CancellationToken ct){
  var row=await db.Set<PaymentTransaction>().AsNoTracking().SingleAsync(p=>p.Id==command,ct);var attempt=await db.Set<StripeCheckoutAttempt>().SingleAsync(a=>a.PaymentId==command,ct);if(row.State!="pending")throw Invalid("PAYMENT_NOT_PENDING","View the recorded payment status.");StripeSessionSnapshot session;
  if(attempt.SessionId is not null)session=await gateway.RetrieveAsync(attempt.SessionId,ct);
  else{if(attempt.CreatedAt<DateTimeOffset.UtcNow.AddMinutes(-55))throw Invalid("RECONCILIATION_REQUIRED","Checkout creation window expired; reconcile before any new charge attempt.");var invoice=await db.Set<Invoice>().AsNoTracking().SingleAsync(i=>i.Id==row.InvoiceId,ct);var name=await db.Set<InvoiceLine>().AsNoTracking().Where(l=>l.InvoiceId==invoice.Id&&l.Position==1).Select(l=>l.Description).SingleAsync(ct);session=await gateway.CreateAsync(new(row.Id,invoice.Id,invoice.OrganizationId,name,settings.ChargeFor(row.Amount,row.Currency).Currency.ToLowerInvariant(),MinorUnits(settings.ChargeFor(row.Amount,row.Currency).Amount,settings.ChargeFor(row.Amount,row.Currency).Currency),attempt.ReturnOrigin,attempt.CreatedAt),ct);Validate(session,row,invoice);attempt.SessionId=session.Id;attempt.Version=Guid.NewGuid();row=await db.Set<PaymentTransaction>().SingleAsync(p=>p.Id==command,ct);row.ProviderReference=session.Id;row.UpdatedAt=DateTimeOffset.UtcNow;await db.SaveChangesAsync(ct);}
  var expectedInvoice=await db.Set<Invoice>().AsNoTracking().SingleAsync(i=>i.Id==row.InvoiceId,ct);Validate(session,row,expectedInvoice);if(attempt.SessionId!=session.Id)throw Invalid("SESSION_MISMATCH","Unexpected provider session.",400);
  if(session.Live||session.Status!="open"||!Uri.TryCreate(session.Url,UriKind.Absolute,out var url)||url.Scheme!="https"||url.Host!="checkout.stripe.com"||url.UserInfo!="")throw Invalid("CHECKOUT_UNAVAILABLE","No valid open Stripe Sandbox hosted checkout was returned.");return new(command,session.Url!);
 }
 /// <summary>Card checkout for adding branches to the active paid term; the amount is quoted on the server.</summary>
 public async Task<BranchAddOnQuote> AddOnQuoteAsync(string user,int add,CancellationToken ct){var c=await Owner(user,ct);return await BranchAddOns.QuoteAsync(db,c.OrganizationId,add,DateTimeOffset.UtcNow,ct);}
 public async Task<StripeCheckoutLink> AddOnCheckoutAsync(string user,Guid command,int add,CancellationToken ct){if(add<1||add>BranchAddOns.MaxBranches)throw Invalid("INVALID_BRANCH_COUNT","Choose between 1 and 100 additional branches.",400);settings.Require();var c=await Owner(user,ct);if(command==Guid.Empty)throw Invalid("COMMAND_REQUIRED","A checkout command identifier is required.",400);
  await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){await BillingLock(c.OrganizationId,ct);
   await ExpireAbandonedAsync(c.OrganizationId,ct);
   var existing=await db.Set<PaymentTransaction>().SingleOrDefaultAsync(p=>p.Id==command,ct);
   if(existing is not null){var old=await db.Set<Invoice>().AsNoTracking().SingleAsync(i=>i.Id==existing.InvoiceId,ct);if(old.OrganizationId!=c.OrganizationId)throw Invalid("FORBIDDEN","Checkout command is not authorized for this organization.",403);if(existing.Provider!=Provider||!old.Number.StartsWith(BranchAddOns.StripePrefix,StringComparison.Ordinal))throw Invalid("COMMAND_CONFLICT","Checkout command belongs to another request.");var oldQuantity=await db.Set<InvoiceLine>().AsNoTracking().Where(l=>l.InvoiceId==old.Id&&l.Position==1).Select(l=>l.Quantity).SingleAsync(ct);if(oldQuantity!=add)throw Invalid("COMMAND_CONFLICT","The original checkout has a different branch count.");}
   else{
    var now=DateTimeOffset.UtcNow;await RequireNoPendingAddOnAsync(db,c.OrganizationId,ct);
    var q=await BranchAddOns.QuoteAsync(db,c.OrganizationId,add,now,ct);_=MinorUnits(q.Total,q.Currency);_=MinorUnits(settings.ChargeFor(q.Total,q.Currency).Amount,settings.ChargeFor(q.Total,q.Currency).Currency);
    var invoice=new Invoice{OrganizationId=c.OrganizationId,SubscriptionId=q.SubscriptionId,Number=BranchAddOns.StripePrefix+command.ToString("N"),Currency=q.Currency,Total=q.Total,State="pending",IssuedAt=now,CreatedAt=now,UpdatedAt=now};
    db.Add(invoice);db.Add(new InvoiceLine{InvoiceId=invoice.Id,Position=1,Description="Add "+add+" branches until "+q.EndDate.ToString("yyyy-MM-dd"),Quantity=add,UnitAmount=q.UnitAmount,Total=q.Total,CreatedAt=now,UpdatedAt=now});db.Add(new PaymentTransaction{Id=command,InvoiceId=invoice.Id,Provider=Provider,IdempotencyKey="wusool-stripe-"+command.ToString("N"),Currency=invoice.Currency,Amount=invoice.Total,State="pending",CreatedAt=now,UpdatedAt=now});db.Add(new StripeCheckoutAttempt{PaymentId=command,PlanPriceId=q.PriceId,PeriodMonths=q.PeriodMonths,ReturnOrigin=settings.Origin,CreatedAt=now});await db.SaveChangesAsync(ct);
   }await tx.CommitAsync(ct);
  }
  return await OpenSessionAsync(command,ct);
 }
 /// <summary>Only one unpaid add-on (card or CliQ) may exist at a time, so capacity is never sold twice.</summary>
 internal static async Task RequireNoPendingAddOnAsync(WusoolDbContext db,Guid org,CancellationToken ct){if(await(from p in db.Set<PaymentTransaction>() join i in db.Set<Invoice>() on p.InvoiceId equals i.Id where i.OrganizationId==org&&p.State=="pending"&&(i.Number.StartsWith(BranchAddOns.StripePrefix)||i.Number.StartsWith(BranchAddOns.CliqPrefix)) select p.Id).AnyAsync(ct))throw Invalid("ADDON_IN_PROGRESS","An add-branches payment is already in progress. Finish or reconcile it from your payment history first.");}
 void Validate(StripeSessionSnapshot s,PaymentTransaction p,Invoice i){if(s.Live||!s.Id.StartsWith("cs_test_",StringComparison.Ordinal)||s.Mode!="payment"||s.AccountId!=settings.AccountId||s.Reference!=p.Id.ToString("N")||s.Currency!=settings.ChargeFor(p.Amount,p.Currency).Currency.ToLowerInvariant()||s.Amount!=MinorUnits(settings.ChargeFor(p.Amount,p.Currency).Amount,settings.ChargeFor(p.Amount,p.Currency).Currency)||p.Amount!=i.Total||p.Currency!=i.Currency||!s.Metadata.TryGetValue("wusool_payment",out var payment)||payment!=p.Id.ToString("N")||!s.Metadata.TryGetValue("wusool_invoice",out var invoice)||invoice!=i.Id.ToString("N")||!s.Metadata.TryGetValue("wusool_organization",out var org)||org!=i.OrganizationId.ToString("N"))throw Invalid("STRIPE_PAYMENT_MISMATCH","Provider payment does not match the immutable server invoice.",400);}
 public async Task CancelPendingAddOnAsync(string user, Guid id, CancellationToken ct)
 {
  var context = await Owner(user, ct);
  var checkout = await (
   from payment in db.Set<PaymentTransaction>().AsNoTracking()
   join invoice in db.Set<Invoice>().AsNoTracking() on payment.InvoiceId equals invoice.Id
   join attempt in db.Set<StripeCheckoutAttempt>().AsNoTracking() on payment.Id equals attempt.PaymentId
   where payment.Id == id && payment.Provider == Provider && invoice.OrganizationId == context.OrganizationId
    && invoice.Number.StartsWith(BranchAddOns.StripePrefix)
   select new { Payment = payment, Invoice = invoice, attempt.SessionId }).SingleOrDefaultAsync(ct)
   ?? throw Invalid("NOT_FOUND", "Add-branches payment unavailable.", 404);
  if (checkout.Payment.State == "expired") return;
  if (checkout.Payment.State != "pending")
   throw Invalid("PAYMENT_NOT_PENDING", "Only a pending card payment can be cancelled.");

  if (checkout.SessionId is null)
  {
   await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
   await BillingLock(context.OrganizationId, ct);
   // A recent request may still be creating its provider session.
   await ExpireAbandonedAsync(context.OrganizationId, ct, id);
   if (!await db.Set<PaymentTransaction>().AsNoTracking().AnyAsync(p => p.Id == id && p.State == "expired", ct))
    throw Invalid("RECONCILIATION_REQUIRED", "This checkout is still being reconciled. Refresh its status before trying again.");
   await transaction.CommitAsync(ct);
   return;
  }

  settings.Require();
  var session = await gateway.RetrieveAsync(checkout.SessionId, ct);
  if (session.Id != checkout.SessionId)
   throw Invalid("SESSION_MISMATCH", "Unexpected provider session.", 400);
  Validate(session, checkout.Payment, checkout.Invoice);
  if (session.PaymentStatus == "unpaid" && session.Status == "open")
   session = await gateway.ExpireAsync(checkout.SessionId, ct);
  if (session.Id != checkout.SessionId || session.Status != "expired" || session.PaymentStatus != "unpaid")
   throw Invalid("PAYMENT_NOT_CANCELLED", "The provider did not confirm cancellation. Check the recorded payment status.");
  await Apply(session, id, null, null, ct);
  if (!await db.Set<PaymentTransaction>().AsNoTracking().AnyAsync(p => p.Id == id && p.State == "expired", ct))
   throw Invalid("PAYMENT_NOT_CANCELLED", "The payment state changed. Check the recorded payment status.");
 }
 public async Task<StripePaymentStatus> StatusAsync(string user,Guid id,bool reconcile,CancellationToken ct){settings.Require();var c=await Owner(user,ct);var pair=await(from p in db.Set<PaymentTransaction>().AsNoTracking() join i in db.Set<Invoice>().AsNoTracking() on p.InvoiceId equals i.Id where p.Id==id&&p.Provider==Provider&&i.OrganizationId==c.OrganizationId select new{payment=p,invoice=i}).SingleOrDefaultAsync(ct)??throw Invalid("NOT_FOUND","Payment unavailable.",404);var attempt=await db.Set<StripeCheckoutAttempt>().AsNoTracking().SingleAsync(a=>a.PaymentId==id,ct);if(reconcile&&attempt.SessionId is not null)await Apply(await gateway.RetrieveAsync(attempt.SessionId,ct),id,null,null,ct);else if(reconcile&&attempt.SessionId is null){await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await BillingLock(c.OrganizationId,ct);await ExpireAbandonedAsync(c.OrganizationId,ct);await tx.CommitAsync(ct);}var result=await db.Set<PaymentTransaction>().AsNoTracking().SingleAsync(p=>p.Id==id,ct);var now=DateTimeOffset.UtcNow;var active=await db.Set<Subscription>().AsNoTracking().AnyAsync(s=>s.Id==pair.invoice.SubscriptionId&&s.Status=="active"&&s.StartDate<=now&&s.EndDate>now,ct);return new(id,result.State,result.Currency,result.Amount,active);}
 public async Task WebhookAsync(string raw,string signature,CancellationToken ct){settings.Require();database.Require();Event e;try{e=EventUtility.ConstructEvent(raw,signature,settings.WebhookSecret,tolerance:300);}catch(Exception ex)when(ex is StripeException or ArgumentException or System.Text.Json.JsonException){throw Invalid("INVALID_STRIPE_SIGNATURE","Invalid Stripe webhook.",400);}if(e.Livemode||e.Account is not null&&e.Account!=settings.AccountId)throw Invalid("STRIPE_ENVIRONMENT_MISMATCH","Unexpected event account/environment.",400);if(e.Type is not("checkout.session.completed" or "checkout.session.async_payment_succeeded" or "checkout.session.async_payment_failed" or "checkout.session.expired"))return;if(e.Data.Object is not Stripe.Checkout.Session hint||!hint.Id.StartsWith("cs_test_"))throw Invalid("INVALID_STRIPE_EVENT","Invalid session event.",400);var hash=SHA256.HashData(Encoding.UTF8.GetBytes(raw));var existing=await db.Set<PaymentProviderEvent>().AsNoTracking().SingleOrDefaultAsync(x=>x.Provider==Provider&&x.ExternalId==e.Id,ct);if(existing is not null){if(!existing.PayloadHash.SequenceEqual(hash))throw Invalid("EVENT_REPLAY_MISMATCH","Conflicting provider event.",400);return;}var session=await gateway.RetrieveAsync(hint.Id,ct);if(!session.Metadata.TryGetValue("wusool_payment",out var value)||!Guid.TryParseExact(value,"N",out var id))throw Invalid("UNKNOWN_STRIPE_PAYMENT","Unknown payment.",400);await Apply(session,id,e.Id,hash,ct);}
 async Task Apply(StripeSessionSnapshot session,Guid id,string? eventId,byte[]? hash,CancellationToken ct){var org=await(from payment in db.Set<PaymentTransaction>().AsNoTracking() join invoice in db.Set<Invoice>().AsNoTracking() on payment.InvoiceId equals invoice.Id where payment.Id==id&&payment.Provider==Provider select (Guid?)invoice.OrganizationId).SingleOrDefaultAsync(ct)??throw Invalid("UNKNOWN_PAYMENT","Payment unavailable.",400);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await BillingLock(org,ct);if(eventId is not null){var prior=await db.Set<PaymentProviderEvent>().AsNoTracking().SingleOrDefaultAsync(e=>e.Provider==Provider&&e.ExternalId==eventId,ct);if(prior is not null){if(!prior.PayloadHash.SequenceEqual(hash!))throw Invalid("EVENT_REPLAY_MISMATCH","Conflicting provider event.",400);await tx.CommitAsync(ct);return;}}var p=await db.Set<PaymentTransaction>().SingleOrDefaultAsync(p=>p.Id==id&&p.Provider==Provider,ct)??throw Invalid("UNKNOWN_PAYMENT","Payment unavailable.",400);var i=await db.Set<Invoice>().SingleAsync(i=>i.Id==p.InvoiceId,ct);var a=await db.Set<StripeCheckoutAttempt>().SingleAsync(a=>a.PaymentId==id,ct);Validate(session,p,i);if(a.SessionId is not null&&a.SessionId!=session.Id)throw Invalid("SESSION_MISMATCH","Unexpected provider session.",400);a.SessionId=session.Id;p.ProviderReference=session.Id;var sub=await db.Set<Subscription>().Include(s=>s.Entitlements).SingleAsync(s=>s.Id==i.SubscriptionId,ct);var now=DateTimeOffset.UtcNow;var addOn=BranchAddOns.IsAddOn(i.Number);
  if(session.Status=="complete"&&session.PaymentStatus=="paid"){if(string.IsNullOrEmpty(session.PaymentIntentId)||!session.PaymentIntentId.StartsWith("pi_"))throw Invalid("PAYMENT_INTENT_MISSING","Verified payment identifier required.",400);if(a.PaymentIntentId is not null&&a.PaymentIntentId!=session.PaymentIntentId)throw Invalid("PAYMENT_INTENT_MISMATCH","Unexpected payment identifier.",400);a.PaymentIntentId=session.PaymentIntentId;if(p.State!="succeeded"&&addOn){p.State="succeeded";p.ConfirmedAt=now;i.State="paid";await BranchAddOns.ApplyAsync(db,sub,await db.Set<InvoiceLine>().Where(l=>l.InvoiceId==i.Id&&l.Position==1).Select(l=>l.Quantity).SingleAsync(ct),now,ct);}else if(p.State!="succeeded"){p.State="succeeded";p.ConfirmedAt=now;i.State="paid";sub.Status=await db.Set<Organization>().AnyAsync(o=>o.Id==i.OrganizationId&&!o.IsDeleted&&o.Status=="active"&&o.ApprovalStatus=="approved",ct)?"active":"activation-held";sub.StartDate=now;sub.EndDate=now.AddMonths(a.PeriodMonths);sub.UpdatedAt=now;sub.Version=Guid.NewGuid();}}
  else if(session.Status=="expired"&&p.State!="succeeded"){p.State="expired";i.State="expired";if(!addOn){sub.Status="cancelled";sub.Version=Guid.NewGuid();sub.UpdatedAt=now;}}
  p.Version=Guid.NewGuid();p.UpdatedAt=now;i.Version=Guid.NewGuid();i.UpdatedAt=now;a.Version=Guid.NewGuid();if(eventId is not null)db.Add(new PaymentProviderEvent{Provider=Provider,ExternalId=eventId,TransactionId=id,PayloadHash=hash!,SignatureVerifiedAt=now,ReceivedAt=now,ProcessedAt=now,CreatedAt=now,UpdatedAt=now});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
 }
}
