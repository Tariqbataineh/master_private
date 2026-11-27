CREATE   TRIGGER dbo.TR_Branches_ActiveCapacity ON dbo.Branches AFTER INSERT,UPDATE AS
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

