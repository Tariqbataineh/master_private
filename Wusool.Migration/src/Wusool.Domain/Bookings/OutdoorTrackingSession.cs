namespace Wusool.Domain.Bookings;
// Latest position only. Never a permanent location-history collection.
public sealed class OutdoorTrackingSession : Wusool.Domain.Schema.IVersionedSchemaRecord
{
 public Guid Id {get;set;}=Guid.NewGuid();
 public Guid BookingId {get;set;}
 public string UserId {get;set;}="";
 public Guid BranchId {get;set;}
 public string State {get;set;}="active";
 public DateTimeOffset StartedAt {get;set;}
 public DateTimeOffset ExpiresAt {get;set;}
 public DateTimeOffset? EndedAt {get;set;}
 public decimal? Latitude {get;set;}
 public decimal? Longitude {get;set;}
 public double? Accuracy {get;set;}
 public DateTimeOffset? ObservedAt {get;set;}
 public DateTimeOffset? ReceivedAt {get;set;}
 public DateTimeOffset? RouteRequestedAt {get;set;}
 public Guid Version {get;set;}
 public DateTimeOffset CreatedAt {get;set;}
 public DateTimeOffset UpdatedAt {get;set;}
}
