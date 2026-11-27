-- English + Arabic display names/descriptions for the published catalog organizations.
-- Written through dbo.v136_OrganizationTranslations (INSTEAD OF triggers -> dbo.LocalizedTexts).
-- Idempotent: rows that already exist for (organization, language) are updated, never duplicated.
-- Apply: sqlcmd -S DESKTOP-D59CRII -d Wusool_Dev -E -C -b -i tools\data\organization-translations.sql
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRAN;

DECLARE @t TABLE (OrganizationId uniqueidentifier, Language nvarchar(10), Name nvarchar(200), Description nvarchar(1000) NULL);
INSERT @t VALUES
 ('B7950871-375D-4256-B6D9-FB8C11AC4F33', N'en', N'Horizon Organization (QA)', NULL),
 ('B7950871-375D-4256-B6D9-FB8C11AC4F33', N'ar', N'مؤسسة هورايزن (QA)', NULL),

 ('80756224-BECB-5941-8BA8-7AC8D2B637E1', N'en', N'Orange Coding Academy',
   N'A free training program in coding and professional skills, with competitive admission and hands-on training. Applications and cohort dates are handled through the academy''s platform.'),
 ('80756224-BECB-5941-8BA8-7AC8D2B637E1', N'ar', N'أكاديمية أورنج للبرمجة',
   N'برنامج تدريبي مجاني للبرمجة والمهارات المهنية، مع قبول تنافسي وتدريب عملي. التقديم ومواعيد الدفعات عبر منصة الأكاديمية.'),

 ('99FE3DF1-839E-51FB-AF1B-2A0FFA4CEB2D', N'en', N'Bank al Etihad',
   N'Banking services for individuals and businesses, with a directory of branches across Jordan.'),
 ('99FE3DF1-839E-51FB-AF1B-2A0FFA4CEB2D', N'ar', N'بنك الاتحاد',
   N'خدمات مصرفية للأفراد والشركات، مع دليل الفروع في الأردن.'),

 ('86AD7937-99E5-5B13-8858-D1E043CA35F7', N'en', N'Civil Status and Passports Department',
   N'A directory of Civil Status and Passports offices across the governorates, with links to the official services.'),
 ('86AD7937-99E5-5B13-8858-D1E043CA35F7', N'ar', N'دائرة الأحوال المدنية والجوازات',
   N'دليل مكاتب الأحوال المدنية والجوازات ضمن المحافظات، وروابط الخدمات الرسمية.'),

 ('22C5FD53-EF76-5D5B-9798-C99D852ACC27', N'en', N'Orange Jordan',
   N'Telecommunications, internet, mobile lines and Orange Money, according to the services listed for each shop.'),
 ('22C5FD53-EF76-5D5B-9798-C99D852ACC27', N'ar', N'شركة أورنج الأردن',
   N'خدمات الاتصالات والإنترنت وخطوط الموبايل وOrange Money حسب الخدمات المدرجة لكل معرض.'),

 ('B2C00F8A-3323-5C7A-8CB5-78F5F6C8AC58', N'en', N'Ministry of Digital Economy and Entrepreneurship',
   N'The ministry headquarters and the government service centers it supervises. Each service in a center is attributed to the entity that provides it.'),
 ('B2C00F8A-3323-5C7A-8CB5-78F5F6C8AC58', N'ar', N'وزارة الاقتصاد الرقمي والريادة',
   N'مقر الوزارة ومراكز الخدمات الحكومية التي تشرف عليها. تُنسب كل خدمة داخل المركز للجهة المقدمة لها.');

-- Views with INSTEAD OF triggers cannot be updated through a join, so correlate instead.
UPDATE dbo.v136_OrganizationTranslations
SET Name = (SELECT t.Name FROM @t t WHERE t.OrganizationId = v136_OrganizationTranslations.OrganizationId AND t.Language = v136_OrganizationTranslations.Language),
    Description = (SELECT t.Description FROM @t t WHERE t.OrganizationId = v136_OrganizationTranslations.OrganizationId AND t.Language = v136_OrganizationTranslations.Language),
    Version = NEWID(),
    UpdatedAt = SYSDATETIMEOFFSET()
WHERE EXISTS (
  SELECT 1 FROM @t t
  WHERE t.OrganizationId = v136_OrganizationTranslations.OrganizationId
    AND t.Language = v136_OrganizationTranslations.Language
    AND (t.Name <> v136_OrganizationTranslations.Name OR ISNULL(t.Description, N'') <> ISNULL(v136_OrganizationTranslations.Description, N'')));

INSERT dbo.v136_OrganizationTranslations (Id, OrganizationId, Language, Name, Description, Version, CreatedAt, UpdatedAt)
SELECT NEWID(), t.OrganizationId, t.Language, t.Name, t.Description, NEWID(), SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET()
FROM @t t
WHERE EXISTS (SELECT 1 FROM dbo.Organizations o WHERE o.Id = t.OrganizationId)
  AND NOT EXISTS (SELECT 1 FROM dbo.v136_OrganizationTranslations v WHERE v.OrganizationId = t.OrganizationId AND v.Language = t.Language);

COMMIT;
SELECT Language, COUNT(*) AS rows FROM dbo.v136_OrganizationTranslations GROUP BY Language;
