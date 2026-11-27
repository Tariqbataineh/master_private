using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Wusool.BalancedPreparation.Final136;

/// <summary>Offline final-model preparation. Inherits connection, command and save prohibitions.
/// Not registered with Web, not a runtime replacement, and has no automatic migration path.</summary>
public sealed class Safe136DbContext(DbContextOptions<Safe136DbContext> options) : BalancedPreparationDbContext(options)
{
 protected override bool RetainLegacy => false;
 protected override void OnModelCreating(ModelBuilder model)
 {
  base.OnModelCreating(model);
  Safe136Model.Configure(model);
 }
 public static Safe136DbContext Offline() => new(new DbContextOptionsBuilder<Safe136DbContext>().UseSqlServer().Options);
}

internal static class Safe136Model
{
 internal static readonly string[] ChangedTables = ["Bookings","Subscriptions","LocalizedTexts","CatalogTerms","AccommodationNeeds","CatalogServices","TicketServices","BranchFacilities"];
 internal static JsonObject Descriptor()
 {
  using var stream=typeof(Safe136Model).Assembly.GetManifestResourceStream("Wusool.BalancedPreparation.Final136.Schema136.json")!;
  return JsonNode.Parse(stream)!.AsObject();
 }
 internal static void Configure(ModelBuilder model)
 {
  var schema=Descriptor();
  model.Entity<Wusool.Domain.Bookings.Booking>().Ignore(x=>x.Proposal);
  model.Entity<Wusool.Domain.Billing.Subscription>().Ignore(x=>x.Entitlements);
  string[] retired=["BookingProposals","SubscriptionEntitlements","OrganizationTranslations","BranchTranslations","ServiceTranslations","TicketServiceTranslations","AccessibilityFeatures","ServiceCategories","BookingSupportNeeds","InterviewSupport"];
  foreach(var e in model.Model.GetEntityTypes().Where(e=>retired.Contains(e.GetTableName())).ToArray())model.Ignore(e.ClrType);
  // Preserve the legacy Identity schema: passkey data is not an independent mapped entity in the existing model.
  model.Ignore<Microsoft.AspNetCore.Identity.IdentityPasskeyData>();
  var builders=model.Model.GetEntityTypes().Where(e=>e.GetTableName()!=null&&!e.IsOwned()&&e.BaseType==null).ToDictionary(e=>e.GetTableName()!,e=>model.Entity(e.ClrType));
  foreach(var name in ChangedTables)
  {
   if(!builders.ContainsKey(name))builders[name]=model.SharedTypeEntity(name,typeof(Dictionary<string,object>));
   var b=builders[name];var t=schema[name]!;
   b.ToTable(name,table=> { var i=0;foreach(var c in t["checks"]!.AsArray())table.HasCheckConstraint($"CK_{name}_Safe136_{++i}",c!.GetValue<string>()); });
   foreach(var column in t["columns"]!.AsArray())
   {
    var c=column!;var n=c["name"]!.GetValue<string>();
    var property=b.Metadata.GetProperties().FirstOrDefault(p=>p.GetColumnName()==n);
    var type=SqlType(c);var clr=ClrType(c);
    var p=property==null?b.Property(clr,n):b.Property(property.ClrType,property.Name);
    p.HasColumnName(n).HasColumnType(type).IsRequired(!c["is_nullable"]!.GetValue<bool>());
    if(n=="Version")p.IsConcurrencyToken().ValueGeneratedNever();
    if(c["is_computed"]?.GetValue<bool>()==true)p.HasComputedColumnSql(c["computed_definition"]!.GetValue<string>(),stored:true);
    else if(c["default_definition"]!=null)p.HasDefaultValueSql(c["default_definition"]!.GetValue<string>());
    else if(n=="ProposalPresent"||n=="EntitlementPresent")p.HasDefaultValue(false);
    else if(n=="Id" && clr==typeof(Guid))p.ValueGeneratedNever();
   }
   var pk=t["indexes"]!.AsArray().First(i=>i!["name"]!.GetValue<string>().StartsWith("PK_"))!;
   b.HasKey(Columns(b,pk["columns"]!)).HasName(pk["name"]!.GetValue<string>()).IsClustered(pk["clustered"]?.GetValue<bool>()??false);
  }
  // Principal keys are immutable identity/scope columns; never mutable Present bits.
  foreach(var name in ChangedTables)
  {
   var b=builders[name];var t=schema[name]!;
   foreach(var fk in b.Metadata.GetForeignKeys().ToArray())b.Metadata.RemoveForeignKey(fk);
   foreach(var index in t["indexes"]!.AsArray())
   {
    var i=index!;if(i["name"]!.GetValue<string>().StartsWith("PK_"))continue;
    var ix=b.HasIndex(Columns(b,i["columns"]!)).HasDatabaseName(i["name"]!.GetValue<string>()).IsUnique(i["is_unique"]!.GetValue<bool>()).IsClustered(i["clustered"]?.GetValue<bool>()??false);
    if(i["filter"]!=null)ix.HasFilter(i["filter"]!.GetValue<string>());
   }
   foreach(var item in t["foreignKeys"]!.AsArray())
   {
    var f=item!;var parent=builders[f["parent"]!.GetValue<string>()];
    var relation=b.HasOne(parent.Metadata.Name, null).WithMany().HasForeignKey(Columns(b,f["columns"]!)).HasPrincipalKey(Columns(parent,f["parentColumns"]!));
    relation.OnDelete(DeleteBehavior.NoAction).HasConstraintName(f["name"]!.GetValue<string>());
   }
  }
 }
 private static string[] Columns(EntityTypeBuilder b,JsonNode columns)=>columns.AsArray().Select(c=> {var name=c!.GetValue<string>();return b.Metadata.GetProperties().Single(p=>p.GetColumnName()==name).Name;}).ToArray();
 private static string SqlType(JsonNode c)
 {
  var t=c["type"]!.GetValue<string>();var len=c["max_length"]?.GetValue<int>()??0;
  return t switch {"nvarchar" or "nchar"=>$"{t}({(len<0?"max":(len/2).ToString())})","varchar" or "char" or "varbinary" or "binary"=>$"{t}({(len<0?"max":len.ToString())})","decimal" or "numeric"=>$"{t}({c["precision"]},{c["scale"]})","datetimeoffset" or "datetime2" or "time"=>$"{t}({c["scale"]})",_=>t};
 }
 private static Type ClrType(JsonNode c)
 {
  var t=c["type"]!.GetValue<string>();var type=t switch {"uniqueidentifier"=>typeof(Guid),"bit"=>typeof(bool),"int"=>typeof(int),"bigint"=>typeof(long),"smallint"=>typeof(short),"tinyint"=>typeof(byte),"date"=>typeof(DateOnly),"datetimeoffset"=>typeof(DateTimeOffset),"datetime2" or "datetime"=>typeof(DateTime),"time"=>typeof(TimeSpan),"decimal" or "numeric"=>typeof(decimal),"float"=>typeof(double),"real"=>typeof(float),"binary" or "varbinary"=>typeof(byte[]),_=>typeof(string)};
  return c["is_nullable"]!.GetValue<bool>()&&type.IsValueType?typeof(Nullable<>).MakeGenericType(type):type;
 }
}




