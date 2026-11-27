using System.ComponentModel.DataAnnotations;
namespace Wusool.Web.Models.UserPages;
public sealed class SupportRequestViewModel
{
    public Guid? BookingId { get; set; }
    public Guid CommandId { get; set; }
    [Required, StringLength(120)] public string Subject { get; set; } = "";
    [Required, StringLength(4000)] public string Description { get; set; } = "";
}
