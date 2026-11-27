using Wusool.Domain.Schema.Catalog;
namespace Wusool.BalancedPreparation.Final136;

/// <summary>Lossless row adapters only, never authority checks. Resolved owner/branch arguments
/// MUST be read from SQL under existing organization/branch authorization in the future cutover service.</summary>
public static class Safe136Rows
{
 public static Dictionary<string,object?> From(OrganizationTranslation old,Guid storageId)=>Text(storageId,"organization",old.Id,old.OrganizationId,null,null,null,old.Language,old.Name,old.Description,null,old.Version,old.CreatedAt,old.UpdatedAt);
 public static Dictionary<string,object?> From(BranchTranslation old,Guid storageId,Guid sqlOrganizationId)=>Text(storageId,"branch",old.Id,sqlOrganizationId,old.BranchId,null,null,old.Language,old.Name,old.Description,null,old.Version,old.CreatedAt,old.UpdatedAt);
 public static Dictionary<string,object?> From(ServiceTranslation old,Guid storageId,Guid sqlOrganizationId)=>Text(storageId,"catalog-service",old.Id,sqlOrganizationId,null,old.ServiceId,null,old.Language,old.Name,old.Description,old.Instructions,old.Version,old.CreatedAt,old.UpdatedAt);
 public static Dictionary<string,object?> From(TicketServiceTranslation old,Guid storageId,Guid sqlBranchId,Guid sqlOrganizationId)=>Text(storageId,"ticket-service",old.Id,sqlOrganizationId,sqlBranchId,null,old.TicketServiceId,old.Language,old.Name,old.Description,old.Instructions,old.Version,old.CreatedAt,old.UpdatedAt);
 private static Dictionary<string,object?> Text(Guid id,string kind,Guid legacy,Guid org,Guid? branch,Guid? service,Guid? ticket,string language,string name,string? description,string? instructions,Guid version,DateTimeOffset created,DateTimeOffset updated)=>new()
 { ["Id"]=id,["ResourceKind"]=kind,["LegacyId"]=legacy,["OrganizationId"]=org,["BranchId"]=branch,["CatalogServiceId"]=service,["TicketServiceId"]=ticket,["Language"]=language,["Name"]=name,["Description"]=description,["Instructions"]=instructions,["Version"]=version,["CreatedAt"]=created,["UpdatedAt"]=updated };
 // TargetId is computed by SQL; never provide a conflicting trusted target value.
 public static Dictionary<string,object?> From(AccessibilityFeature old)=>Term("accessibility-feature",old.Id,old.Code,old.Name,old.Description,null,old.Version,old.CreatedAt,old.UpdatedAt);
 public static Dictionary<string,object?> From(ServiceCategory old)=>Term("service-category",old.Id,old.Code,old.Name,old.Description,old.ParentId,old.Version,old.CreatedAt,old.UpdatedAt);
 private static Dictionary<string,object?> Term(string ns,Guid id,string code,string name,string? description,Guid? parent,Guid version,DateTimeOffset created,DateTimeOffset updated)=>new()
 { ["Namespace"]=ns,["Id"]=id,["Code"]=code,["Name"]=name,["Description"]=description,["ParentId"]=parent,["Version"]=version,["CreatedAt"]=created,["UpdatedAt"]=updated };
}
