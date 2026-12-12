using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Catalog;
namespace Wusool.Infrastructure.Catalog;
public sealed partial class TicketServices
{
 private static void ValidateExtras(TicketServiceEdit item)
 {
  foreach(var name in new[]{item.NameEn,item.NameAr})if(name?.Length>500)throw Invalid();
  foreach(var text in new[]{item.DescriptionEn,item.DescriptionAr})if(text?.Length>10000)throw Invalid();
  if(item.Hours!=null)Normalize(item.Hours);
 }
 private static HoursInput Normalize(ServiceHoursEdit input)=>BranchHours.Normalize(new(input.WorkingHours??new[]{"sunday","monday","tuesday","wednesday","thursday","friday","saturday"}.ToDictionary(d=>d,_=>new HoursDay(false,"","",null)),input.SpecialHours,input.ClosedDates));
 private void Extras(ManagementActor actor,TicketService entity,TicketServiceEdit item,List<TicketServiceTranslation> translations)
 {
  foreach(var (lang,name,description)in new[]{("en",item.NameEn,item.DescriptionEn),("ar",item.NameAr,item.DescriptionAr)}){
   if(name is null&&description is null)continue;var old=translations.SingleOrDefault(t=>t.TicketServiceId==entity.Id&&t.Language==lang);
   if(name==""&&string.IsNullOrWhiteSpace(description)){if(old!=null){db.Remove(old);translations.Remove(old);}continue;}
   var actualName=name?.Trim()??old?.Name;if(string.IsNullOrWhiteSpace(actualName))throw new ResourceFailure(400,"VALIDATION_ERROR","A translated description requires an explicit translated name.");
   if(old==null){old=new(){TicketServiceId=entity.Id,Language=lang};db.Add(old);translations.Add(old);}old.Name=actualName;if(description!=null)old.Description=description.Trim();
  }
  if(item.Hours is not {} hours)return;
  if(hours.WorkingHours==null&&hours.SpecialHours.Count==0&&hours.ClosedDates.Count==0){entity.OperatingScheduleId=null;return;}
  var normalized=Normalize(hours);var plan=BranchHours.Plan(actor.UserId,entity.BranchId,normalized);if(hours.WorkingHours==null)plan.Week.Clear();plan.ContentHash=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(hours));db.Add(plan);entity.OperatingScheduleId=plan.Id;
 }
 private async Task<IReadOnlyList<TicketServiceData>> Enrich(Guid branch,IReadOnlyList<TicketServiceData> values,CancellationToken ct)
 {
  var ids=values.Select(v=>v.Id).ToArray();var translations=await db.TicketServiceTranslations.AsNoTracking().Where(t=>ids.Contains(t.TicketServiceId)&&(t.Language=="en"||t.Language=="ar")).Select(t=>new{t.TicketServiceId,t.Language,t.Name,t.Description}).ToListAsync(ct);var names=translations.ToDictionary(t=>(t.TicketServiceId,t.Language));
  var links=await db.Set<TicketService>().AsNoTracking().Where(t=>ids.Contains(t.Id)).Select(t=>new{t.Id,t.OperatingScheduleId}).ToDictionaryAsync(t=>t.Id,t=>t.OperatingScheduleId,ct);var plans=await ServiceSchedules.Load(db,branch,links.Values.OfType<Guid>(),ct);
  return values.Select(v=>{var en=names.GetValueOrDefault((v.Id,"en"));var ar=names.GetValueOrDefault((v.Id,"ar"));ServiceHoursEdit? hours=null;if(links[v.Id] is Guid key){var plan=plans[key];var dto=BranchHours.Dto(plan);hours=new(plan.Week.Count==0?null:dto.WorkingHours,dto.SpecialHours,dto.ClosedDates);}return v with{NameEn=en?.Name,NameAr=ar?.Name,DescriptionEn=en?.Description,DescriptionAr=ar?.Description,Hours=hours};}).ToArray();
 }
}
