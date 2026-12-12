using Wusool.Application.Catalog;

namespace Wusool.Application.Communication;

public sealed record SupportData(Guid Id,string Subject,string Description,string Status,DateTimeOffset CreatedAt,Guid Version);
public sealed record SupportReplyData(Guid Id,string Body,bool FromRequester,DateTimeOffset SentAt);
public sealed record SupportThread(SupportData Request,IReadOnlyList<SupportReplyData> Items,int Total,int Page,int PageSize);
public interface ISupportRequests
{
    Task<SupportData> CreateAsync(string owner,Guid command,string subject,string description,CancellationToken ct);
    Task<SupportData> CreateForBookingAsync(string owner,Guid command,Guid booking,string subject,string description,CancellationToken ct);
    Task<SupportData?> GetAsync(string owner,Guid id,CancellationToken ct);
    Task<CatalogPage<SupportData>> ListAsync(string owner,int page,int pageSize,CancellationToken ct);
    Task<SupportThread> ThreadAsync(string owner,Guid id,int page,CancellationToken ct);
    Task<SupportData> ReplyAsync(string owner,Guid id,Guid command,Guid expected,string body,CancellationToken ct);
}
