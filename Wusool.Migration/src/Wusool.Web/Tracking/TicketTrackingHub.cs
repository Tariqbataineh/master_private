using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
namespace Wusool.Web.Tracking;
[Authorize(Roles="User,Organization")]
public sealed class TicketTrackingHub(OutdoorTracking service):Hub
{
 public static string Group(Guid booking)=>"outdoor-ticket:"+booking.ToString("N");
 public async Task Subscribe(Guid booking){await service.Scope(Context.User!,booking,false,Context.ConnectionAborted);await Groups.AddToGroupAsync(Context.ConnectionId,Group(booking));}
 // Groups only receive opaque invalidations, never GPS. Every subsequent read reauthorizes against SQL.
 public Task Unsubscribe(Guid booking)=>Groups.RemoveFromGroupAsync(Context.ConnectionId,Group(booking));
}
