using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Communication;
namespace Wusool.BalancedPreparation;

// Called only by the existing authorized booking/recruitment/admin commands,
// inside their existing transaction. Recipient comes from that command's SQL context.
// Historical conversion uses BalancedCompatibility.From and never calls these helpers.
public static class BalancedNotificationProducer
{
 public static PersonalNotification New(UserNotification command,DateTimeOffset now)
 {
  var row=BalancedCompatibility.From(command);Validate(row,now);
  if(row.CreatedAt==default)row.CreatedAt=now;
  if(row.Version==Guid.Empty)row.Version=Guid.NewGuid();
  return row; // User UpdatedAt intentionally remains NULL.
 }
 public static PersonalNotification New(AdminNotification command,DateTimeOffset now)
 {
  var row=BalancedCompatibility.From(command);Validate(row,now);
  if(row.CreatedAt==default)row.CreatedAt=now;
  row.UpdatedAt=now;
  if(row.Version==Guid.Empty)row.Version=Guid.NewGuid();
  return row;
 }
 private static void Validate(PersonalNotification row,DateTimeOffset now)
 {
  if(now==default||row.Id==Guid.Empty||string.IsNullOrWhiteSpace(row.RecipientUserId)||row.RecipientUserId.Length>450)
   throw new ArgumentException("An actual command ID, verified recipient and creation time are required.");
 }
}
