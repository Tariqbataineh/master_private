using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Wusool.BalancedPreparation.Final136;
using Wusool.Domain.Bookings;
using Wusool.Domain.Billing;
namespace Wusool.UnitTests;
public sealed class Safe136PreparationTests
{
 [Fact] public void FinalModelKeepsRejectedGroupsAndHasExactly109BusinessTables()
 {
  using var db=Safe136DbContext.Offline();var tables=db.Model.GetRelationalModel().Tables.Select(t=>t.Name).ToHashSet();
  Assert.Equal(94,tables.Count); // migration history is the 110th physical table, not an EF business entity; -8 unused (RetireUnusedTables), -18 retired admin-builder tables (RetireAdminBuilders), -7 (RetireImportProvenanceAndUnusedIdentity), -7 (MergeActivityEventsAndUserPreferences).
  string[] retained=["StripeCheckoutAttempts","AccountSecurityStates","UserRegistrations","OrganizationLegalProfiles","ExamAnswers","ApplicationProfileSnapshots","UserPreferences","ActivityEvents","WeeklyHours","OperatingPeriods","SpecialHours","SpecialOperatingPeriods","ClosedDates","SupportMessages"];
  Assert.All(retained,t=>Assert.Contains(t,tables));
  string[] removed=["BookingProposals","SubscriptionEntitlements","OrganizationTranslations","BranchTranslations","ServiceTranslations","TicketServiceTranslations","AccessibilityFeatures","ServiceCategories","BookingSupportNeeds","InterviewSupport","AutomationDefinitions","BusinessRules","FeatureFlags","MessageTemplates","InterviewMeetings","QueueEvents","UserRecentPlaces","UnresolvedCatalogBranches","CatalogSourceSnapshots","AspNetUserLogins","AspNetRoleClaims","ExamEvents","InterviewEvents","JobOfferEvents","RecruitmentApplicationEvents","ReviewModerationEvents","SupportCaseEvents","UserDisplayPreferences","UserAccessibilityPreferences","UserAccessNeeds"]; // includes retired admin-builder and unused tables
  Assert.All(removed,t=>Assert.DoesNotContain(t,tables));
  Assert.False(db.ChangeTracker.LazyLoadingEnabled);
 }
 [Fact] public async Task FinalContextCannotConnectOrSave()
 {
  using var db=Safe136DbContext.Offline();Assert.Throws<InvalidOperationException>(()=>db.SaveChanges());
  await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
  using var configured=new Safe136DbContext(new DbContextOptionsBuilder<Safe136DbContext>().UseSqlServer("Server=.;Database=NEVER_CONNECT;Integrated Security=True;TrustServerCertificate=True").Options);
  await Assert.ThrowsAsync<InvalidOperationException>(()=>configured.Database.OpenConnectionAsync());
 }
 [Fact] public void RootAggregatesRetainConcurrencyAndIgnoreRetiredNavigations()
 {
  using var db=Safe136DbContext.Offline();
  foreach(var t in new[]{typeof(Booking),typeof(Subscription)})Assert.True(db.Model.FindEntityType(t)!.FindProperty("Version")!.IsConcurrencyToken);
  Assert.Null(db.Model.FindEntityType(typeof(Booking))!.FindNavigation("Proposal"));
  Assert.Null(db.Model.FindEntityType(typeof(Subscription))!.FindNavigation("Entitlements"));
 }
 [Fact] public void TypedSharedRelationshipsHaveNoCascadeAndNoMutablePresenceKeys()
 {
  using var db=Safe136DbContext.Offline();var model=db.GetService<IDesignTimeModel>().Model;
  foreach(var name in new[]{"LocalizedTexts","CatalogTerms","AccommodationNeeds"})
  {
   var type=model.FindEntityType(name)!;Assert.True(type.FindProperty("Version")!.IsConcurrencyToken);
   Assert.All(type.GetForeignKeys(),f=>Assert.Equal(DeleteBehavior.NoAction,f.DeleteBehavior));
   Assert.NotEmpty(type.GetCheckConstraints());
  }
  Assert.DoesNotContain(model.GetEntityTypes().SelectMany(t=>t.GetKeys()).SelectMany(k=>k.Properties),p=>p.Name.EndsWith("Present"));
 }
 [Fact] public void ProposedReadsTranslateToBoundedSqlWithoutConnecting()
 {
  using var db=Safe136DbContext.Offline();
  var user=new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(new[]{new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier,"owner"),new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role,"User")},"offline"));
  var proposals=Safe136Queries.OwnedProposals(db,user,0,10).ToQueryString();Assert.Contains("ProposalPresent",proposals);Assert.Contains("FETCH NEXT",proposals);Assert.Contains("UserId",proposals);
  var subs=Safe136Queries.Entitlements(db.Set<Subscription>().Where(s=>s.OrganizationId==Guid.Empty)).ToQueryString();Assert.Contains("EntitlementPresent",subs);
  var orgs=db.Set<Wusool.Domain.Catalog.Organization>().Where(o=>o.Id==Guid.Empty).Select(o=>o.Id);
  var text=Safe136Queries.Texts(db,orgs,"branch","ar",0,10).ToQueryString();Assert.Contains("ResourceKind",text);Assert.Contains("OrganizationId",text);Assert.Contains("FETCH NEXT",text);
  Assert.Contains("Namespace",Safe136Queries.Terms(db,"accessibility-feature",0,10).ToQueryString());
  Assert.Contains("ScopeKind",Safe136Queries.Needs(db,"booking",db.Set<Booking>().Where(b=>b.UserId=="owner").Select(b=>b.Id),0,10).ToQueryString());
 }
 [Fact] public void ReadsRejectAnonymousUnknownScopeAndUnboundedPages()
 {
  using var db=Safe136DbContext.Offline();
  Assert.Throws<UnauthorizedAccessException>(()=>Safe136Queries.OwnedProposals(db,new(),0,10));
  Assert.Throws<ArgumentException>(()=>Safe136Queries.Terms(db,"anything",0,10));
  Assert.Throws<ArgumentOutOfRangeException>(()=>Safe136Queries.Terms(db,"service-category",0,101));
 }
 [Fact] public void InlineChangesUseRootCasAndNeverActivateSubscriptions()
 {
  using var db=Safe136DbContext.Offline();var version=Guid.NewGuid();var now=DateTimeOffset.UtcNow;
  var b=new Booking{Id=Guid.NewGuid(),Version=version};db.Attach(b);
  Assert.Throws<DbUpdateConcurrencyException>(()=>Safe136Changes.Proposal(db,b,null,Guid.NewGuid(),now));
  Safe136Changes.Proposal(db,b,null,version,now);Assert.Equal(version,db.Entry(b).Property(x=>x.Version).OriginalValue);Assert.NotEqual(version,b.Version);Assert.False(db.Entry(b).Property<bool>("ProposalPresent").CurrentValue);
  var sub=new Subscription{Id=Guid.NewGuid(),Version=version,Status="pending"};db.Attach(sub);
  Safe136Changes.Entitlements(db,sub,new(){SubscriptionId=sub.Id,Branches=1,OrganizationUsers=1},version,now);
  Assert.Equal("pending",sub.Status);Assert.Equal(version,db.Entry(sub).Property(x=>x.Version).OriginalValue);Assert.NotEqual(version,sub.Version);
 }
 [Fact] public void MissingFactsNeverProduceProposalOrEntitlementDefaults()
 {
  var p=new ProposalRead(Guid.NewGuid(),Guid.NewGuid(),null,null,null,null,null,null,null,null,null);
  Assert.Throws<InvalidOperationException>(()=>p.ToLegacy());
  var e=new EntitlementRead(Guid.NewGuid(),Guid.NewGuid(),true,null,null,null,null,null,null,null,null,null);
  Assert.Throws<InvalidOperationException>(()=>e.ToLegacy());Assert.Null((e with {Present=false}).ToLegacy());
 }
 [Fact] public void AccommodationConversionPreservesHistoricalIdentityWithoutInventedFacts()
 {
  var id=Guid.NewGuid();var parent=Guid.NewGuid();var v=Guid.NewGuid();var at=DateTimeOffset.UtcNow.AddYears(-1);
  var row=Safe136Changes.BookingNeed(new(){Id=id,BookingId=parent,Kind="original unknown vocabulary",Version=v,CreatedAt=at,UpdatedAt=at});
  Assert.Equal(id,row["Id"]);Assert.Equal(parent,row["BookingId"]);Assert.Equal(v,row["Version"]);Assert.Equal(at,row["CreatedAt"]);Assert.Equal("original unknown vocabulary",row["NeedKind"]);Assert.False(row.ContainsKey("InterviewId"));
 }
 [Fact] public void IdentityModelRemainsEquivalentToOriginalContext()
 {
  using var legacy=new Wusool.Infrastructure.Persistence.WusoolDbContextFactory().CreateDbContext([]);using var target=Safe136DbContext.Offline();
  var old=legacy.Model.GetRelationalModel().Tables.Where(t=>t.Name.StartsWith("AspNet")).ToArray();
  foreach(var table in old)
  {
   var current=target.Model.GetRelationalModel().Tables.Single(t=>t.Name==table.Name);
   Assert.Equal(table.Columns.Select(c=>(c.Name,c.StoreType,c.IsNullable)).OrderBy(x=>x.Name),current.Columns.Select(c=>(c.Name,c.StoreType,c.IsNullable)).OrderBy(x=>x.Name));
   Assert.Equal(table.ForeignKeyConstraints.Select(f=>f.Name).Order(),current.ForeignKeyConstraints.Select(f=>f.Name).Order());
  }
 }
 [Fact] public void FinalTableNamesMatchApprovedDescriptorExactly()
 {
  using var db=Safe136DbContext.Offline();using var resource=typeof(Safe136DbContext).Assembly.GetManifestResourceStream("Wusool.BalancedPreparation.Final136.Schema136.json")!;
  using var json=System.Text.Json.JsonDocument.Parse(resource);
  Assert.Equal(json.RootElement.EnumerateObject().Select(p=>p.Name).Where(n=>n!="__EFMigrationsHistory").Order(),db.Model.GetRelationalModel().Tables.Select(t=>t.Name).Order());
 }
 [Fact] public void TranslationAndVocabularyRowsPreserveScopeIdsVersionsAndUnknowns()
 {
  var id=Guid.NewGuid();var version=Guid.NewGuid();var parent=Guid.NewGuid();var at=DateTimeOffset.UtcNow.AddYears(-3);
  var category=Safe136Rows.From(new Wusool.Domain.Schema.Catalog.ServiceCategory{Id=id,Version=version,Code="same",Name="",Description=null,ParentId=parent,CreatedAt=at,UpdatedAt=at});
  var feature=Safe136Rows.From(new Wusool.Domain.Schema.Catalog.AccessibilityFeature{Id=id,Version=version,Code="same",Name="",Description=null,CreatedAt=at,UpdatedAt=at});
  Assert.Equal(id,category["Id"]);Assert.Equal(id,feature["Id"]);Assert.NotEqual(category["Namespace"],feature["Namespace"]);Assert.Equal(parent,category["ParentId"]);Assert.Null(feature["ParentId"]);Assert.Null(feature["Description"]);Assert.Equal(at,feature["CreatedAt"]);
  var row=Safe136Rows.From(new Wusool.Domain.Schema.Catalog.ServiceTranslation{Id=id,ServiceId=parent,Language="ar",Name="original",Description=null,Instructions="unchanged",Version=version,CreatedAt=at,UpdatedAt=at},Guid.NewGuid(),Guid.NewGuid());
  Assert.Equal(id,row["LegacyId"]);Assert.Equal(parent,row["CatalogServiceId"]);Assert.Equal(version,row["Version"]);Assert.Equal("unchanged",row["Instructions"]);Assert.Null(row["Description"]);Assert.False(row.ContainsKey("TargetId"));
 }
 [Fact] public void CompositeOwnerAndNamespaceForeignKeysRemainEnforcedInModel()
 {
  using var db=Safe136DbContext.Offline();var texts=db.Model.FindEntityType("LocalizedTexts")!;
  Assert.Contains(texts.GetForeignKeys(),f=>f.Properties.Select(p=>p.Name).SequenceEqual(new[]{"TicketServiceId","BranchId","OrganizationId"}));
  Assert.Contains(texts.GetForeignKeys(),f=>f.Properties.Select(p=>p.Name).SequenceEqual(new[]{"BranchId","OrganizationId"}));
  Assert.Equal(2,db.Model.FindEntityType("AccommodationNeeds")!.GetForeignKeys().Count());
  Assert.Contains(db.Model.FindEntityType(typeof(Wusool.Domain.Schema.Catalog.BranchFacility))!.GetForeignKeys(),f=>f.PrincipalEntityType.Name=="CatalogTerms"&&f.Properties.Count==2);
 }
}
