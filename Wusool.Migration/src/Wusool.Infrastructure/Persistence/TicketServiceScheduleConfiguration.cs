using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Catalog;
namespace Wusool.Infrastructure.Persistence;
public sealed class TicketServiceScheduleConfiguration:IEntityTypeConfiguration<TicketService>
{
 public void Configure(EntityTypeBuilder<TicketService> b)=>b.HasOne<OperatingSchedule>().WithMany().HasForeignKey(s=>new{s.OperatingScheduleId,s.BranchId}).HasPrincipalKey(p=>new{p.Id,p.BranchId}).OnDelete(DeleteBehavior.NoAction);
}
