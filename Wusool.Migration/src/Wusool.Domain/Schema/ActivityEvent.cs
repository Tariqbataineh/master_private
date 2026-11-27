namespace Wusool.Domain.Schema;

/// <summary>
/// One append-only activity log for recruitment, review-moderation and support-case history
/// (table ActivityEvents, migration MergeActivityEvents). Each derived type keeps its own typed,
/// foreign-keyed subject column; the Kind discriminator selects the type.
/// </summary>
public abstract class ActivityEvent : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? ActorId { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
