using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Profiles;
using Wusool.Domain.Profiles;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Profiles;

// SQL-only private storage. A separate DbContext prevents an upload from
// being accidentally enlisted in the caller's metadata transaction.
public sealed class PrivateProfileFileStore(
    DbContextOptions<WusoolDbContext> options,
    Consolidation136Settings architecture) : IProfileFileStore
{
    private WusoolDbContext Open() => new(options, architecture);

    private static void ValidateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) ||
            !Guid.TryParseExact(key, "N", out _))
            throw new IOException("Invalid private document key.");
    }

    public async Task<string> WriteAsync(byte[] bytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length == 0)
            throw new IOException("Empty private documents are not allowed.");

        var key = Guid.NewGuid().ToString("N");
        await using var db = Open();
        db.PrivateStoredFiles.Add(new PrivateStoredFile
        {
            StorageKey = key,
            Content = bytes,
            Sha256 = SHA256.HashData(bytes),
            Size = bytes.LongLength,
            CreatedAt = DateTimeOffset.UtcNow,
            IsConfirmed = false
        });
        await db.SaveChangesAsync(cancellationToken);
        return key;
    }

    public async Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken)
    {
        ValidateKey(key);
        await using var db = Open();
        var file = await db.PrivateStoredFiles.AsNoTracking()
            .Where(x => x.StorageKey == key && !x.IsRetired)
            .Select(x => new { x.Content, x.Size, x.Sha256 })
            .SingleOrDefaultAsync(cancellationToken);
        if (file is null)
            throw new FileNotFoundException("Private document not found in SQL Server.");
        if (file.Content.LongLength != file.Size ||
            file.Sha256.Length != 32 ||
            !CryptographicOperations.FixedTimeEquals(SHA256.HashData(file.Content), file.Sha256))
            throw new IOException("Private document integrity verification failed.");
        return file.Content;
    }

    public async Task ConfirmAsync(string key, CancellationToken cancellationToken)
    {
        ValidateKey(key);
        await using var db = Open();
        var affected = await db.PrivateStoredFiles
            .Where(x => x.StorageKey == key && !x.IsRetired)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsConfirmed, true), cancellationToken);
        if (affected != 1)
            throw new IOException("Private document confirmation failed.");
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        ValidateKey(key);
        await using var db = Open();
        await db.PrivateStoredFiles.Where(x => x.StorageKey == key && !x.IsRetired)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRetired, true), cancellationToken);
    }
}
