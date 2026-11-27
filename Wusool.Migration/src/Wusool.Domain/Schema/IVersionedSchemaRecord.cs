namespace Wusool.Domain.Schema;

public interface IVersionedSchemaRecord
{
 Guid Version { get; set; }
 DateTimeOffset CreatedAt { get; set; }
 DateTimeOffset UpdatedAt { get; set; }
}
