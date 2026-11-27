using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Wusool.Infrastructure.Persistence;

/// <summary>Source-only expanded migration model. All legacy entities remain until separately approved retirement.</summary>
public static class Consolidation136ExpandedModel
{
 public static void Configure(ModelBuilder model)
 {
  using var stream=typeof(Consolidation136ExpandedModel).Assembly.GetManifestResourceStream("Wusool.Infrastructure.Persistence.Consolidation136.Schema136.json")!;
  var schema=JsonNode.Parse(stream)!.AsObject();
  var names=new[]{"SavedItems","PersonalNotifications","CatalogTerms","LocalizedTexts","AccommodationNeeds","Bookings","Subscriptions","UserProfiles","CatalogServices","TicketServices","BranchFacilities"};
  var builders=model.Model.GetEntityTypes().Where(e=>e.GetTableName()!=null&&!e.IsOwned()&&e.BaseType==null).ToDictionary(e=>e.GetTableName()!,e=>e);
  var targets=new Dictionary<string,EntityTypeBuilder>();
  foreach(var name in names)
  {
   var b=builders.TryGetValue(name,out var entity)?model.Entity(entity.ClrType):model.SharedTypeEntity(name,typeof(Dictionary<string,object>));targets[name]=b;
   b.ToTable(name);
   foreach(var item in schema[name]!["columns"]!.AsArray())
   {
    var c=item!;var column=c["name"]!.GetValue<string>();
    var p=b.Metadata.GetProperties().FirstOrDefault(p=>p.GetColumnName()==column);
    if(p!=null)continue;
    var property=b.Property(TypeOf(c),column).HasColumnType(SqlType(c)).IsRequired(!c["is_nullable"]!.GetValue<bool>());
    if(column=="Version")property.IsConcurrencyToken();
    if(column=="Id"||column=="Version")property.ValueGeneratedNever();
    if(c["computed"]!=null)property.HasComputedColumnSql(c["computed"]!.GetValue<string>().Replace(" PERSISTED",""),true);
    else if(column.EndsWith("Present"))property.HasDefaultValue(false);
    else if(column=="FeatureNamespace")property.HasDefaultValue("accessibility-feature");
    else if(column=="CategoryNamespace")property.HasDefaultValue("service-category");
   }
   if(!builders.ContainsKey(name))
   {
    var key=schema[name]!["indexes"]!.AsArray().First(x=>x!["name"]!.GetValue<string>().StartsWith("PK_"))!;
    b.HasKey(Cols(b,key["columns"]!)).HasName(key["name"]!.GetValue<string>()).IsClustered(key["clustered"]?.GetValue<bool>()??false);
    var i=0;foreach(var check in schema[name]!["checks"]!.AsArray())b.ToTable(t=>t.HasCheckConstraint($"CK_{name}_136_{++i}",check!.GetValue<string>()));
   }
  }
  foreach(var name in names)
  {
   var b=targets[name];
   foreach(var item in schema[name]!["indexes"]!.AsArray())
   {
    var i=item!;var indexName=i["name"]!.GetValue<string>();if(indexName.StartsWith("PK_"))continue;
    var columns=Cols(b,i["columns"]!);
    if(b.Metadata.GetKeys().Any(x=>x.Properties.Select(p=>p.Name).SequenceEqual(columns)))
    {b.HasAlternateKey(columns).HasName(indexName);continue;}
    if(builders.ContainsKey(name) && i["is_unique"]!.GetValue<bool>() && i["filter"]==null && !b.Metadata.GetIndexes().Any(x=>x.Properties.Select(p=>p.Name).SequenceEqual(columns)))
    {b.HasAlternateKey(columns).HasName(indexName);continue;}
    var index=b.HasIndex(columns).HasDatabaseName(indexName).IsUnique(i["is_unique"]!.GetValue<bool>()).IsClustered(i["clustered"]?.GetValue<bool>()??false);
    if(i["filter"]!=null)index.HasFilter(i["filter"]!.GetValue<string>());
   }
   // Canonical-table FKs are additive; old consumer FKs are replaced only in the separately gated cutover.
   if(builders.ContainsKey(name) && name is not ("Bookings" or "BranchFacilities" or "CatalogServices" or "TicketServices"))continue;
   foreach(var item in schema[name]!["foreignKeys"]!.AsArray())
   {
    var f=item!;
    if(builders.ContainsKey(name) && !f["columns"]!.AsArray().Any(c=>c!.GetValue<string>().StartsWith("Proposal")||c.GetValue<string>().EndsWith("Namespace")))continue;
    var pn=f["parent"]!.GetValue<string>();var parent=targets.TryGetValue(pn,out var p)?p:model.Entity(builders[pn].ClrType);
    b.HasOne(parent.Metadata.Name,null).WithMany().HasForeignKey(Cols(b,f["columns"]!)).HasPrincipalKey(Cols(parent,f["parentColumns"]!)).OnDelete(DeleteBehavior.NoAction).HasConstraintName(f["name"]!.GetValue<string>());
   }
  }
 }
 private static string[] Cols(EntityTypeBuilder b,JsonNode columns)=>columns.AsArray().Select(c=>b.Metadata.GetProperties().Single(p=>p.GetColumnName()==c!.GetValue<string>()).Name).ToArray();
 private static string SqlType(JsonNode c)
 {
  var t=c["type"]!.GetValue<string>();var len=c["max_length"]?.GetValue<int>()??0;
  return t switch {"nvarchar" or "nchar"=>$"{t}({(len<0?"max":(len/2).ToString())})","varchar" or "char" or "varbinary" or "binary"=>$"{t}({(len<0?"max":len.ToString())})","decimal" or "numeric"=>$"{t}({c["precision"]},{c["scale"]})","datetimeoffset" or "datetime2" or "time"=>$"{t}({c["scale"]})",_=>t};
 }
 private static Type TypeOf(JsonNode c)
 {
  var t=c["type"]!.GetValue<string>();var type=t switch {"uniqueidentifier"=>typeof(Guid),"bit"=>typeof(bool),"int"=>typeof(int),"bigint"=>typeof(long),"date"=>typeof(DateOnly),"datetimeoffset"=>typeof(DateTimeOffset),"decimal"=>typeof(decimal),"float"=>typeof(double),"binary" or "varbinary"=>typeof(byte[]),_=>typeof(string)};
  return c["is_nullable"]!.GetValue<bool>()&&type.IsValueType?typeof(Nullable<>).MakeGenericType(type):type;
 }
}
