using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wusool.Infrastructure.Persistence;

namespace Wusool.UnitTests;

public sealed class UnicodeTextTests
{
 [Fact]
 public void EveryInventoriedPageHasUtf8SourceAndCharset()
 {
  var directory=new DirectoryInfo(AppContext.BaseDirectory);
  while(directory is not null&&!File.Exists(Path.Combine(directory.FullName,"src/Wusool.Web/Compatibility/FrontendDocuments.json")))directory=directory.Parent;
  Assert.NotNull(directory);
  var project=directory!.FullName;
  var web=Path.Combine(project,"src/Wusool.Web");
  using var inventory=JsonDocument.Parse(File.ReadAllText(Path.Combine(web,"Compatibility/FrontendDocuments.json")));
  var pages=inventory.RootElement.GetProperty("pages").EnumerateArray().ToArray();
  Assert.Equal(97,pages.Length); // -22 retired admin pages, -3 removed admin pages (Documents, Roles, Notifications), -10 user pages with no admin/organization link
  foreach(var page in pages)
  {
   // Every page is served from its compiled Razor view; there is no raw HTML copy.
   Assert.True(page.TryGetProperty("razorView",out var view)&&view.ValueKind==JsonValueKind.String,page.GetProperty("route").GetString());
   Check(Path.Combine(web,view.GetString()!));
  }
  static void Check(string file)
  {
   var text=new UTF8Encoding(false,true).GetString(File.ReadAllBytes(file));
   Assert.Contains("charset=\"utf-8\"",text,StringComparison.OrdinalIgnoreCase);
   Assert.DoesNotContain('\ufffd',text);
   Assert.DoesNotContain('\u256a',text);
   Assert.DoesNotContain('\u2518',text);
  }
 }

 [Fact]
 public void CatalogHumanTextRemainsUnicodeInSqlModel()
 {
  using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer().Options,new(false,FinalModelOnly:true));
  var tables=new[]{"Organizations","Branches","TicketServices","CatalogServices","LocalizedTexts","BranchDeclaredServices","BranchMedia"};
  var properties=db.Model.GetEntityTypes().Where(e=>tables.Contains(e.GetTableName())).SelectMany(e=>e.GetProperties()).Where(p=>p.ClrType==typeof(string)&&new[]{"Name","Description","PublicDescription","Instructions","Address","City","Phone","Caption"}.Contains(p.Name)).ToArray();
  Assert.NotEmpty(properties);
  Assert.All(properties,p=>Assert.NotEqual(false,p.IsUnicode()));
 }

 [Theory]
 [InlineData("بنك الاتحاد — WUSOOL")]
 [InlineData("وصول العربية 123 English <>&")]
 public void DefaultWebJsonPreservesMixedLanguageText(string value)
 {
  var options=new JsonSerializerOptions(JsonSerializerDefaults.Web);
  var bytes=JsonSerializer.SerializeToUtf8Bytes(new Payload(value),options);
  Assert.Equal(value,JsonSerializer.Deserialize<Payload>(bytes,options)!.Text);
 }
 private sealed record Payload(string Text);
}
