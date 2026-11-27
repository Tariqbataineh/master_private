using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wusool.Application.Profiles;
using Wusool.Domain.Profiles;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Profiles;

namespace Wusool.BalancedPreparation;

// Inactive candidate of the existing profile service. No Web DI registration.

public sealed class BalancedUserProfileService(BalancedPreparationDbContext db,IProfileFileStore files,ILogger<BalancedUserProfileService> logger) : IUserProfileService
{
    public static readonly IReadOnlyDictionary<string,string> CareerFields = Wusool.Infrastructure.Profiles.UserProfileService.CareerFields;
    private static ProfileFailure Missing()=>new(404,"PROFILE_NOT_FOUND","No saved profile exists. Create your own profile explicitly.");
    private static ProfileFailure Stale()=>new(412,"CONFLICT","The profile changed. Reload and review before saving again.");
    private async Task<UserProfile> Load(string userId,CancellationToken ct)=>await db.Set<UserProfile>().SingleOrDefaultAsync(x=>x.UserId==userId,ct)??throw Missing();
    private static CvMetadata Metadata(UserCvDocument d)=>new(d.Id,d.OriginalName,d.MediaType,d.Size,d.CreatedAt);
    private async Task<VersionedProfile> Project(UserProfile p,CancellationToken ct)
    {
        p.Career.UserId=p.UserId;
        var doc=await db.Set<UserCvDocument>().AsNoTracking().Where(x=>x.UserId==p.UserId&&x.IsCurrent)
            .Select(x=>new CvMetadata(x.Id,x.OriginalName,x.MediaType,x.Size,x.CreatedAt)).SingleOrDefaultAsync(ct);
        return new(new(p.Name,p.ContactPhone,CareerFields.ToDictionary(x=>x.Key,x=>(string?)typeof(UserCareerProfile).GetProperty(x.Value)!.GetValue(p.Career)),doc,p.Version.ToString("N")),p.Version);
    }
    public async Task<VersionedProfile?> GetAsync(string userId,CancellationToken ct)
    {
        // One snapshot transaction prevents a mixed profile ETag/current-CV projection.
        await using var transaction=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var p=await db.Set<UserProfile>().AsNoTracking().SingleOrDefaultAsync(x=>x.UserId==userId,ct);
        var result=p is null?null:await Project(p,ct);await transaction.CommitAsync(ct);return result;
    }
    public async Task<VersionedCv> GetCvAsync(string userId,CancellationToken ct)
    {
        await using var transaction=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var profile=await db.Set<UserProfile>().AsNoTracking().Where(x=>x.UserId==userId).Select(x=>new{x.Version}).SingleOrDefaultAsync(ct)??throw Missing();
        var cv=await db.Set<UserCvDocument>().AsNoTracking().Where(x=>x.UserId==userId&&x.IsCurrent)
            .Select(x=>new CvMetadata(x.Id,x.OriginalName,x.MediaType,x.Size,x.CreatedAt)).SingleOrDefaultAsync(ct);
        await transaction.CommitAsync(ct);return new(cv,profile.Version);
    }
    private static string? Clean(string key,string? value)
    {
        if(value is null)return null;value=value.Trim();
        if(value.Any(c=>char.IsControl(c)&&!(key=="professionalSummary"&&c is '\r' or '\n' or '\t')))throw new ProfileFailure(400,"VALIDATION_ERROR","Profile text contains unsupported control characters.");
        return value.Length==0?null:value;
    }
    public async Task<VersionedProfile> SaveAsync(string userId,bool create,Guid? expected,IReadOnlyDictionary<string,string?> fields,CancellationToken ct)
    {
        if(fields.Count==0)throw new ProfileFailure(400,"VALIDATION_ERROR","Supply profile fields to save.");
        await using var transaction=await db.Database.BeginTransactionAsync(ct);
        var p=await db.Set<UserProfile>().SingleOrDefaultAsync(x=>x.UserId==userId,ct);
        if(create&&p is not null)throw new ProfileFailure(409,"CONFLICT","A profile already exists. Load it before editing.");
        if(!create&&p is null)throw Missing();
        if(create){p=new(){UserId=userId,Career=new(){UserId=userId}};db.Set<UserProfile>().Add(p);}
        else if(p!.Version!=expected)throw Stale();
        foreach(var (key,input) in fields)
        {
            var value=Clean(key,input);
            if(key=="name"){if(value is null||value.Length>80)throw new ProfileFailure(400,"VALIDATION_ERROR","Name is required and must not exceed 80 characters.");p!.Name=value;}
            else if(key=="phone"){if(value is null||value.Length is <8 or >25)throw new ProfileFailure(400,"VALIDATION_ERROR","Contact phone must contain 8 to 25 characters.");p!.ContactPhone=value;}
            else if(CareerFields.TryGetValue(key,out var property))
            {
                if(key=="professionalSummary"&&value?.Length>4000)throw new ProfileFailure(400,"VALIDATION_ERROR","Professional summary must not exceed 4000 characters.");
                if(key.EndsWith("Url",StringComparison.Ordinal)&&value is not null&&!Uri.TryCreate(value,UriKind.Absolute,out _))throw new ProfileFailure(400,"VALIDATION_ERROR","Provide an absolute URL or leave it empty.");
                typeof(UserCareerProfile).GetProperty(property)!.SetValue(p!.Career,value);
                p.CareerPresent=true;
            }
            else throw new ProfileFailure(400,"VALIDATION_ERROR","Unsupported profile field.");
        }
        if(string.IsNullOrEmpty(p!.Name)||p.ContactPhone.Length is <8 or >25)throw new ProfileFailure(400,"VALIDATION_ERROR","Name and contact phone are required to create a profile.");
        p.Version=Guid.NewGuid();
        try{await db.SaveChangesAsync(ct);var result=await Project(p,ct);await transaction.CommitAsync(ct);return result;}
        catch(DbUpdateConcurrencyException){throw Stale();}
        catch(DbUpdateException e)when(create&&IsUniqueConflict(e)){throw new ProfileFailure(409,"CONFLICT","A profile was created concurrently. Reload before trying again.");}
    }
    private static bool IsUniqueConflict(DbUpdateException e)=>
        e.InnerException is Microsoft.Data.SqlClient.SqlException sql&&sql.Number is 2601 or 2627 ||
        e.InnerException is System.Data.Common.DbException dbError&&dbError.ErrorCode==19&&dbError.Message.Contains("UNIQUE constraint failed",StringComparison.Ordinal);
    public async Task<VersionedProfile> UploadAsync(string userId,Guid expected,CvUpload upload,CancellationToken ct)
    {
        CvContent.Validate(upload);var p=await Load(userId,ct);if(p.Version!=expected)throw Stale();
        string? key=null;var committed=false;var commitAttempted=false;VersionedProfile? saved=null;
        try
        {
            key=await files.WriteAsync(upload.Bytes,ct);
            await using(var transaction=await db.Database.BeginTransactionAsync(ct))
            {
                p.Version=Guid.NewGuid();
                var old=await db.Set<UserCvDocument>().Where(x=>x.UserId==userId&&x.IsCurrent).ToListAsync(ct);
                foreach(var doc in old){doc.IsCurrent=false;doc.DeletionPending=true;}
                // Update aggregate token/retirement before inserting a new filtered-unique current row.
                await db.SaveChangesAsync(ct);
                db.Set<UserCvDocument>().Add(new(){Id=Guid.NewGuid(),UserId=userId,StorageKey=key,OriginalName=upload.Name,MediaType=upload.Type,Size=upload.Bytes.LongLength,Sha256=SHA256.HashData(upload.Bytes),CreatedAt=DateTimeOffset.UtcNow,IsCurrent=true});
                await db.SaveChangesAsync(ct);saved=await Project(p,ct);commitAttempted=true;await transaction.CommitAsync(ct);committed=true;
            }
            try{await files.ConfirmAsync(key,CancellationToken.None);}catch(IOException){logger.LogWarning("CV commit journal requires reconciliation for key {Key}",key);}
            await CleanupRetired(userId);
            // Return the coherent representation captured under the write transaction,
            // not an old tracked version combined with a later current-CV query.
            return saved!;
        }
        catch(DbUpdateConcurrencyException){throw Stale();}
        finally
        {
            // A lost commit acknowledgement is ambiguous. Keep bytes + exact-key journal;
            // deleting could destroy a committed document. Never report success on that path.
            if(key is not null&&!committed&&!commitAttempted)
                try{await files.DeleteAsync(key,CancellationToken.None);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){logger.LogError("Uncommitted CV cleanup requires exact-key recovery: {Key}",key);}
        }
    }
    private async Task CleanupRetired(string userId)
    {
        try
        {
            var retired=await db.Set<UserCvDocument>().AsNoTracking().Where(x=>x.UserId==userId&&x.DeletionPending&&!x.IsCurrent).OrderBy(x=>x.CreatedAt).ThenBy(x=>x.Id).Take(100).Select(x=>new{x.Id,x.StorageKey}).ToListAsync();
            var deleted=new List<Guid>();
            foreach(var old in retired)
            {
                try{await files.DeleteAsync(old.StorageKey,CancellationToken.None);deleted.Add(old.Id);}
                catch(IOException){logger.LogWarning("An exact-key retired CV remains pending deletion.");}
            }
            // One set-based delete restricted to exactly selected/deleted retired keys.
            // Current attachments and any other account are excluded in SQL too.
            if(deleted.Count!=0)await db.Set<UserCvDocument>().Where(x=>x.UserId==userId&&x.DeletionPending&&!x.IsCurrent&&deleted.Contains(x.Id)).ExecuteDeleteAsync();
        }
        catch(Exception e)when(e is IOException or DbUpdateException or System.Data.Common.DbException)
        {logger.LogWarning("Retired CV cleanup is pending; SQL metadata/journal retains the exact document keys.");}
    }
    public async Task<CvDownload> DownloadAsync(string userId,Guid? expected,CancellationToken ct)
    {
        await using var transaction=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var profile=await db.Set<UserProfile>().AsNoTracking().Where(x=>x.UserId==userId).Select(x=>new{x.Version}).SingleOrDefaultAsync(ct)??throw Missing();
        if(expected is not null&&profile.Version!=expected)throw Stale();
        var doc=await db.Set<UserCvDocument>().AsNoTracking().Where(x=>x.UserId==userId&&x.IsCurrent)
            .Select(x=>new{x.StorageKey,x.Sha256,Metadata=new CvMetadata(x.Id,x.OriginalName,x.MediaType,x.Size,x.CreatedAt)})
            .SingleOrDefaultAsync(ct)??throw new ProfileFailure(404,"CV_NOT_FOUND","No CV is attached.");
        var bytes=await files.ReadAsync(doc.StorageKey,ct);
        if(bytes.LongLength!=doc.Metadata.Size||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes),doc.Sha256))throw new IOException("Stored CV integrity verification failed.");
        await transaction.CommitAsync(ct);return new(doc.Metadata,bytes);
    }
}
