namespace Wusool.Application.Profiles;

public sealed record CvMetadata(Guid Id, string Name, string Type, long Size, DateTimeOffset CreatedAt);
public sealed record ProfileData(string Name, string Phone, IReadOnlyDictionary<string,string?> Career, CvMetadata? Cv, string Version);
public sealed record VersionedProfile(ProfileData Data, Guid Version);
public sealed record VersionedCv(CvMetadata? Data, Guid Version);
public sealed record CvUpload(string Name, string Type, byte[] Bytes);
public sealed record CvDownload(CvMetadata Metadata, byte[] Bytes);
public sealed class ProfileFailure(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
public interface IUserProfileService
{
    Task<VersionedProfile?> GetAsync(string userId, CancellationToken cancellationToken);
    Task<VersionedCv> GetCvAsync(string userId, CancellationToken cancellationToken);
    Task<VersionedProfile> SaveAsync(string userId, bool create, Guid? expected,
        IReadOnlyDictionary<string,string?> fields, CancellationToken cancellationToken);
    Task<VersionedProfile> UploadAsync(string userId, Guid expected, CvUpload upload, CancellationToken cancellationToken);
    Task<CvDownload> DownloadAsync(string userId, Guid? expected, CancellationToken cancellationToken);
}
public interface IProfileFileStore
{
    Task<string> WriteAsync(byte[] bytes, CancellationToken cancellationToken);
    Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken);
    Task ConfirmAsync(string key, CancellationToken cancellationToken);
    Task DeleteAsync(string key, CancellationToken cancellationToken);
}
