namespace Wusool.Domain.Schema.Personalization;

// Persistence only. No state defaults, seeded records, permission grants or provider success.

/// <summary>Row of the canonical SavedItems table; the discriminator column is Kind.</summary>
public abstract class SavedItemRecord : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class OrganizationFavorite : SavedItemRecord
{
    public Guid OrganizationId { get; set; }
}

public sealed class ServiceFavorite : SavedItemRecord
{
    public Guid ServiceId { get; set; }
}

public sealed class TicketServiceFavorite : SavedItemRecord
{
    public Guid TicketServiceId { get; set; }
}
