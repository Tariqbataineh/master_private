namespace Wusool.Application.Catalog;
public sealed record UserMediaData(Guid Id,string Name,string Type,long Size,string Url,bool Uploaded);
public sealed record UserMediaDownload(byte[] Bytes,string Name,string Type);
public interface IUserMedia
{
 Task<UserMediaData> UploadAsync(string owner,Guid command,string purpose,string filename,string contentType,byte[] bytes,CancellationToken ct);
 Task<UserMediaDownload> DownloadAsync(string owner,Guid id,CancellationToken ct);
}
