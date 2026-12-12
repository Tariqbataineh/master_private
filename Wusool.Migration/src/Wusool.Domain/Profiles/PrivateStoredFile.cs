
namespace Wusool.Domain.Profiles;

public sealed class PrivateStoredFile
{
    public string StorageKey { get; set; } = string.Empty;

    // Actual document bytes stored in SQL Server.
    public byte[] Content { get; set; } = [];

    // Integrity verification.
    public byte[] Sha256 { get; set; } = [];

    public long Size { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    // Indicates whether the file has been committed
    // to its owning business record.
    public bool IsConfirmed { get; set; }
    public bool IsRetired { get; set; }
}
