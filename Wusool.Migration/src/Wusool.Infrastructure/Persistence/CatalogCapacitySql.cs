namespace Wusool.Infrastructure.Persistence;

// Reviewed, data-preserving EF migration operations. No DELETE/DROP/TRUNCATE.
public static class CatalogCapacitySql
{
    public const string KeyFunction = """
CREATE OR ALTER FUNCTION dbo.WusoolServiceKey(@name nvarchar(500)) RETURNS nvarchar(500)
AS
BEGIN
 DECLARE @key nvarchar(500)=LTRIM(RTRIM(REPLACE(REPLACE(REPLACE(REPLACE(COALESCE(@name,N''),NCHAR(9),N' '),NCHAR(10),N' '),NCHAR(13),N' '),NCHAR(160),N' ')));
 WHILE CHARINDEX(N'  ',@key)>0 SET @key=REPLACE(@key,N'  ',N' ');
 RETURN LOWER(@key COLLATE Latin1_General_100_CI_AS_SC);
END
""";

    public const string Reconcile = """
DECLARE @now datetimeoffset=SYSUTCDATETIME();
DECLARE @actor nvarchar(450)=CONVERT(nvarchar(450),SYSTEM_USER);
-- Hold existing parent ranges until migration commit; concurrent activations wait.
DECLARE @locks bigint;
SELECT @locks=COUNT_BIG(*) FROM dbo.Organizations WITH (UPDLOCK,HOLDLOCK);
SELECT @locks=COUNT_BIG(*) FROM dbo.Branches WITH (UPDLOCK,HOLDLOCK);
DECLARE @retainedBranches TABLE(Id uniqueidentifier);
;WITH ranked AS (
 SELECT b.Id,ROW_NUMBER() OVER(PARTITION BY b.OrganizationId ORDER BY
 (SELECT COUNT(*) FROM dbo.Bookings k WHERE k.BranchId=b.Id AND k.IsDeleted=0 AND k.Status IN ('pending','confirmed','in-progress')) DESC,
 ((SELECT COUNT(*) FROM dbo.Bookings k WHERE k.BranchId=b.Id AND k.IsDeleted=0)+(SELECT COUNT(*) FROM dbo.VisitReviews r WHERE r.BranchId=b.Id)) DESC,
 CASE WHEN b.IsPublished=1 AND b.DetailsComplete=1 THEN 1 ELSE 0 END DESC,
 COALESCE(b.CreatedAt,CONVERT(datetimeoffset,'9999-12-31T23:59:59+00:00')),CONVERT(nvarchar(36),b.Id) COLLATE Latin1_General_100_BIN2) AS n
 FROM dbo.Branches b WHERE b.Active=1 AND b.IsDeleted=0 AND LEN(dbo.WusoolServiceKey(b.Name))>=2
) INSERT @retainedBranches SELECT Id FROM ranked WHERE n<=2;
UPDATE b SET Active=0,IsPublished=0,BookingEnabled=0,Status=N'archived',Version=NEWID(),UpdatedAt=@now
OUTPUT NEWID(),@actor,N'catalog-capacity-archive',N'branch',CONVERT(nvarchar(36),deleted.Id),@now,N'Two-active-branch policy; row and all references retained.'
 INTO dbo.AuditEvents(Id,ActorId,Action,ResourceType,ResourceId,OccurredAt,Reason)
FROM dbo.Branches b WHERE b.Active=1 AND b.IsDeleted=0 AND NOT EXISTS(SELECT 1 FROM @retainedBranches k WHERE k.Id=b.Id);

DECLARE @keys TABLE(BranchId uniqueidentifier,ServiceKey nvarchar(500) COLLATE Latin1_General_100_BIN2);
;WITH candidates AS (
 SELECT s.BranchId,dbo.WusoolServiceKey(s.Name) COLLATE Latin1_General_100_BIN2 AS ServiceKey,
 (SELECT COUNT(*) FROM dbo.Bookings k WHERE k.ServiceId=s.Id AND k.IsDeleted=0 AND k.Status IN ('pending','confirmed','in-progress')) AS LiveBookings,
 (SELECT COUNT(*) FROM dbo.Bookings k WHERE k.ServiceId=s.Id AND k.IsDeleted=0) AS Bookings,1 AS Ticket
 FROM dbo.TicketServices s WHERE s.Active=1 AND s.IsRemoved=0
 UNION ALL
 SELECT s.BranchId,dbo.WusoolServiceKey(s.Name) COLLATE Latin1_General_100_BIN2,0,0,0
 FROM dbo.BranchDeclaredServices s WHERE s.IsArchived=0
), grouped AS (
 SELECT BranchId,ServiceKey,SUM(LiveBookings) AS LiveBookings,SUM(Bookings) AS Bookings,MAX(Ticket) AS Ticket
 FROM candidates WHERE LEN(ServiceKey)>=2 GROUP BY BranchId,ServiceKey
), ranked AS (
 SELECT *,ROW_NUMBER() OVER(PARTITION BY BranchId ORDER BY LiveBookings DESC,Bookings DESC,Ticket DESC,ServiceKey) AS n FROM grouped
) INSERT @keys SELECT BranchId,ServiceKey FROM ranked WHERE n<=4;
;WITH ranked AS (
 SELECT s.Id,s.BranchId,dbo.WusoolServiceKey(s.Name) COLLATE Latin1_General_100_BIN2 AS ServiceKey,
 ROW_NUMBER() OVER(PARTITION BY s.BranchId,dbo.WusoolServiceKey(s.Name) COLLATE Latin1_General_100_BIN2 ORDER BY
 (SELECT COUNT(*) FROM dbo.Bookings k WHERE k.ServiceId=s.Id AND k.IsDeleted=0 AND k.Status IN ('pending','confirmed','in-progress')) DESC,
 (SELECT COUNT(*) FROM dbo.Bookings k WHERE k.ServiceId=s.Id AND k.IsDeleted=0) DESC,s.IsPublished DESC,CONVERT(nvarchar(36),s.Id) COLLATE Latin1_General_100_BIN2) AS n
 FROM dbo.TicketServices s WHERE s.Active=1 AND s.IsRemoved=0
)
UPDATE s SET Active=0,Available=0,IsPublished=0,Status=N'archived',Version=NEWID()
OUTPUT NEWID(),@actor,N'catalog-capacity-archive',N'ticket-service',CONVERT(nvarchar(36),deleted.Id),@now,N'Four combined canonical services policy; service, booking references and history retained.'
 INTO dbo.AuditEvents(Id,ActorId,Action,ResourceType,ResourceId,OccurredAt,Reason)
FROM dbo.TicketServices s JOIN ranked r ON r.Id=s.Id
WHERE r.n>1 OR NOT EXISTS(SELECT 1 FROM @keys k WHERE k.BranchId=r.BranchId AND k.ServiceKey=r.ServiceKey);
;WITH ranked AS (
 SELECT s.BranchId,s.Position,dbo.WusoolServiceKey(s.Name) COLLATE Latin1_General_100_BIN2 AS ServiceKey,
 ROW_NUMBER() OVER(PARTITION BY s.BranchId,dbo.WusoolServiceKey(s.Name) COLLATE Latin1_General_100_BIN2 ORDER BY s.Position) AS n
 FROM dbo.BranchDeclaredServices s WHERE s.IsArchived=0
)
UPDATE s SET IsArchived=1
OUTPUT NEWID(),@actor,N'catalog-capacity-archive',N'declared-service',CONCAT(CONVERT(nvarchar(36),deleted.BranchId),N'/',deleted.Position),@now,N'Four combined canonical services policy; original keyed label retained.'
 INTO dbo.AuditEvents(Id,ActorId,Action,ResourceType,ResourceId,OccurredAt,Reason)
FROM dbo.BranchDeclaredServices s JOIN ranked r ON r.BranchId=s.BranchId AND r.Position=s.Position
WHERE r.n>1 OR NOT EXISTS(SELECT 1 FROM @keys k WHERE k.BranchId=r.BranchId AND k.ServiceKey=r.ServiceKey);
""";

    // Active branches may not exceed the organization's current subscription entitlement
    // (same selection as Subscriptions.CurrentAsync); organizations without one keep two.
    public const string BranchTrigger = """
CREATE OR ALTER TRIGGER dbo.TR_Branches_ActiveCapacity ON dbo.Branches AFTER INSERT,UPDATE AS
BEGIN
 SET NOCOUNT ON;
 DECLARE @locks bigint;
 SELECT @locks=COUNT_BIG(*) FROM dbo.Organizations WITH(UPDLOCK,HOLDLOCK)
 WHERE Id IN(SELECT OrganizationId FROM inserted UNION SELECT OrganizationId FROM deleted);
 IF EXISTS(SELECT b.OrganizationId FROM dbo.Branches b WITH(UPDLOCK,HOLDLOCK)
 WHERE b.Active=1 AND b.IsDeleted=0 AND b.OrganizationId IN(SELECT OrganizationId FROM inserted)
 GROUP BY b.OrganizationId
 HAVING COUNT(*)>ISNULL((SELECT TOP(1) s.EntitlementBranches FROM dbo.Subscriptions s
  WHERE s.OrganizationId=b.OrganizationId AND s.Status=N'active' AND s.StartDate<=SYSDATETIMEOFFSET()
   AND (s.NonExpiring=1 OR s.EndDate>SYSDATETIMEOFFSET()) AND s.EntitlementBranches>0
  ORDER BY CASE WHEN s.Origin=N'admin-grant' THEN 0 ELSE 1 END, s.UpdatedAt DESC, s.Id),2))
 THROW 51002,'BRANCH_LIMIT: active branches exceed the subscription branch entitlement.',1;
END
""";

    public static string EffectiveBranchTrigger => BranchTrigger
        .Replace("TOP(1) s.EntitlementBranches", "MAX(s.EntitlementBranches)", StringComparison.Ordinal)
        .Replace("ORDER BY CASE WHEN s.Origin=N'admin-grant' THEN 0 ELSE 1 END, s.UpdatedAt DESC, s.Id", "", StringComparison.Ordinal);

    // Previous fixed rule, kept for migration rollback only.
    public const string BranchTriggerFixedTwo = """
CREATE OR ALTER TRIGGER dbo.TR_Branches_ActiveCapacity ON dbo.Branches AFTER INSERT,UPDATE AS
BEGIN
 SET NOCOUNT ON;
 DECLARE @locks bigint;
 SELECT @locks=COUNT_BIG(*) FROM dbo.Organizations WITH(UPDLOCK,HOLDLOCK)
 WHERE Id IN(SELECT OrganizationId FROM inserted UNION SELECT OrganizationId FROM deleted);
 IF EXISTS(SELECT b.OrganizationId FROM dbo.Branches b WITH(UPDLOCK,HOLDLOCK)
 WHERE b.Active=1 AND b.IsDeleted=0 AND b.OrganizationId IN(SELECT OrganizationId FROM inserted)
 GROUP BY b.OrganizationId HAVING COUNT(*)>2)
 THROW 51002,'BRANCH_LIMIT: maximum two active branches per organization.',1;
END
""";

    public static string ServiceTrigger(string table,string trigger)
    {
        if(table is not("TicketServices" or "BranchDeclaredServices"))throw new ArgumentException("Unexpected trigger table.");
        return $$"""
CREATE OR ALTER TRIGGER dbo.{{trigger}} ON dbo.{{table}} AFTER INSERT,UPDATE AS
BEGIN
 SET NOCOUNT ON;
 DECLARE @locks bigint;
 SELECT @locks=COUNT_BIG(*) FROM dbo.Branches WITH(UPDLOCK,HOLDLOCK)
 WHERE Id IN(SELECT BranchId FROM inserted UNION SELECT BranchId FROM deleted);
 IF EXISTS(
 SELECT x.BranchId FROM (
  SELECT BranchId,dbo.WusoolServiceKey(Name) COLLATE Latin1_General_100_BIN2 AS ServiceKey FROM dbo.TicketServices WITH(UPDLOCK,HOLDLOCK) WHERE Active=1 AND IsRemoved=0
  UNION
  SELECT BranchId,dbo.WusoolServiceKey(Name) COLLATE Latin1_General_100_BIN2 FROM dbo.BranchDeclaredServices WITH(UPDLOCK,HOLDLOCK) WHERE IsArchived=0
 ) x WHERE x.BranchId IN(SELECT BranchId FROM inserted) GROUP BY x.BranchId HAVING COUNT(*)>4)
 THROW 51004,'SERVICE_LIMIT: maximum four distinct active service names total per branch.',1;
END
""";
    }
    public static string RetentionTrigger(string table)
    {
        if(table is not("Branches" or "TicketServices" or "BranchDeclaredServices" or "PrivateStoredFiles"))throw new ArgumentException("Unexpected retention table.");
        return $$"""
CREATE OR ALTER TRIGGER dbo.TR_{{table}}_Retain ON dbo.{{table}} INSTEAD OF DELETE AS
BEGIN
 SET NOCOUNT ON;
 THROW 51006,'RETENTION_REQUIRED: archive or deactivate this record; permanent deletion is disabled.',1;
END
""";
    }
}
