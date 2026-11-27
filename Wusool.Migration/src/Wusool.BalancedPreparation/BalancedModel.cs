using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Profiles;
namespace Wusool.BalancedPreparation;
internal static class BalancedModel
{
 public static void Configure(ModelBuilder model, bool retainLegacy)
 {
  { var b=model.Entity<SavedItem>();
   b.ToTable("SavedItems", t => {
    t.HasCheckConstraint("CK_SavedItems_Final_1", "([Kind]='organization' AND [OrganizationId] IS NOT NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NULL AND [BranchId] IS NULL) OR ([Kind]='catalog-service' AND [OrganizationId] IS NULL AND [CatalogServiceId] IS NOT NULL AND [TicketServiceId] IS NULL AND [BranchId] IS NULL) OR ([Kind]='service' AND [OrganizationId] IS NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NOT NULL AND [BranchId] IS NULL) OR ([Kind]='branch' AND [OrganizationId] IS NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NULL AND [BranchId] IS NOT NULL)");
    t.HasCheckConstraint("CK_SavedItems_Final_2", "([MigratedFromLegacy]=0 AND [LegacyId] IS NULL AND [LegacyVersion] IS NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL) OR ([MigratedFromLegacy]=1 AND [Kind]='branch' AND [LegacyId] IS NULL AND [LegacyVersion] IS NULL AND [CreatedAt] IS NULL AND [UpdatedAt] IS NULL) OR ([MigratedFromLegacy]=1 AND [Kind]<>'branch' AND [LegacyId] IS NOT NULL AND [LegacyVersion] IS NOT NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL)");
   });
   b.HasKey("Id").HasName("PK_SavedItems").IsClustered();
   b.Property(x=>x.Id).HasColumnType("uniqueidentifier").IsRequired(true).ValueGeneratedNever();
   b.Property(x=>x.UserId).HasColumnType("nvarchar(450)").IsRequired(true).HasMaxLength(450);
   b.Property(x=>x.Kind).HasColumnType("varchar(20)").IsRequired(true).HasMaxLength(20).IsUnicode(false);
   b.Property(x=>x.OrganizationId).HasColumnType("uniqueidentifier").IsRequired(false);
   b.Property(x=>x.CatalogServiceId).HasColumnType("uniqueidentifier").IsRequired(false);
   b.Property(x=>x.TicketServiceId).HasColumnType("uniqueidentifier").IsRequired(false);
   b.Property(x=>x.BranchId).HasColumnType("uniqueidentifier").IsRequired(false);
   b.Property(x=>x.LegacyId).HasColumnType("uniqueidentifier").IsRequired(false);
   b.Property(x=>x.LegacyVersion).HasColumnType("uniqueidentifier").IsRequired(false);
   b.Property(x=>x.Version).HasColumnType("uniqueidentifier").IsRequired(true).IsConcurrencyToken().ValueGeneratedNever();
   b.Property(x=>x.CreatedAt).HasColumnType("datetimeoffset(7)").IsRequired(false);
   b.Property(x=>x.UpdatedAt).HasColumnType("datetimeoffset(7)").IsRequired(false);
   b.Property(x=>x.TargetId).HasColumnType("uniqueidentifier").IsRequired(true).HasComputedColumnSql("COALESCE([OrganizationId],[CatalogServiceId],[TicketServiceId],[BranchId])", stored:true);
   b.Property(x=>x.MigratedFromLegacy).HasColumnType("bit").IsRequired(true);
   b.HasIndex("UserId","Kind","TargetId").HasDatabaseName("UX_SavedItems_User_Kind_Target").IsUnique(true).IsClustered(false);
   b.HasIndex("Kind","LegacyId").HasDatabaseName("UX_SavedItems_Kind_Legacy").IsUnique(true).IsClustered(false).HasFilter("[LegacyId] IS NOT NULL");
   b.HasIndex("OrganizationId").HasDatabaseName("IX_SavedItems_OrganizationId").IsUnique(false).IsClustered(false).HasFilter("[OrganizationId] IS NOT NULL");
   b.HasIndex("CatalogServiceId").HasDatabaseName("IX_SavedItems_CatalogServiceId").IsUnique(false).IsClustered(false).HasFilter("[CatalogServiceId] IS NOT NULL");
   b.HasIndex("TicketServiceId").HasDatabaseName("IX_SavedItems_TicketServiceId").IsUnique(false).IsClustered(false).HasFilter("[TicketServiceId] IS NOT NULL");
   b.HasIndex("BranchId").HasDatabaseName("IX_SavedItems_BranchId").IsUnique(false).IsClustered(false).HasFilter("[BranchId] IS NOT NULL");
   b.HasOne(model.Model.GetEntityTypes().Single(e=>e.GetTableName()=="AspNetUsers").ClrType).WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_SavedItems_User");
   b.HasOne(model.Model.GetEntityTypes().Single(e=>e.GetTableName()=="Organizations").ClrType).WithMany().HasForeignKey("OrganizationId").OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_SavedItems_OrganizationId");
   b.HasOne(model.Model.GetEntityTypes().Single(e=>e.GetTableName()=="CatalogServices").ClrType).WithMany().HasForeignKey("CatalogServiceId").OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_SavedItems_CatalogServiceId");
   b.HasOne(model.Model.GetEntityTypes().Single(e=>e.GetTableName()=="TicketServices").ClrType).WithMany().HasForeignKey("TicketServiceId").OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_SavedItems_TicketServiceId");
   b.HasOne(model.Model.GetEntityTypes().Single(e=>e.GetTableName()=="Branches").ClrType).WithMany().HasForeignKey("BranchId").OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_SavedItems_BranchId");
  }
  { var b=model.Entity<PersonalNotification>();
   b.ToTable("PersonalNotifications", t => {
    t.HasCheckConstraint("CK_PersonalNotifications_Final_1", "([SourceKind]='user' AND [ResourceType] IS NULL AND [ResourceReference] IS NULL AND [UpdatedAt] IS NULL) OR ([SourceKind]='admin' AND [BookingReference] IS NULL AND [UpdatedAt] IS NOT NULL)");
   });
   b.HasKey("SourceKind","Id").HasName("PK_PersonalNotifications").IsClustered();
   b.Property(x=>x.SourceKind).HasColumnType("varchar(8)").IsRequired(true).HasMaxLength(8).IsUnicode(false);
   b.Property(x=>x.Id).HasColumnType("uniqueidentifier").IsRequired(true).ValueGeneratedNever();
   b.Property(x=>x.RecipientUserId).HasColumnType("nvarchar(450)").IsRequired(true).HasMaxLength(450);
   b.Property(x=>x.Title).HasColumnType("nvarchar(500)").IsRequired(true).HasMaxLength(500);
   b.Property(x=>x.Message).HasColumnType("nvarchar(max)").IsRequired(true);
   b.Property(x=>x.ReadAt).HasColumnType("datetimeoffset(7)").IsRequired(false);
   b.Property(x=>x.ResourceType).HasColumnType("nvarchar(100)").IsRequired(false).HasMaxLength(100);
   b.Property(x=>x.ResourceReference).HasColumnType("nvarchar(500)").IsRequired(false).HasMaxLength(500);
   b.Property(x=>x.Version).HasColumnType("uniqueidentifier").IsRequired(true).IsConcurrencyToken().ValueGeneratedNever();
   b.Property(x=>x.CreatedAt).HasColumnType("datetimeoffset(7)").IsRequired(true);
   b.Property(x=>x.UpdatedAt).HasColumnType("datetimeoffset(7)").IsRequired(false);
   b.Property(x=>x.BookingReference).HasColumnType("nvarchar(200)").IsRequired(false).HasMaxLength(200);
   b.HasIndex("RecipientUserId","SourceKind","CreatedAt","Id").HasDatabaseName("IX_PersonalNotifications_Recipient_Source_Created_Id").IsUnique(false).IsClustered(false);
   b.HasOne(model.Model.GetEntityTypes().Single(e=>e.GetTableName()=="AspNetUsers").ClrType).WithMany().HasForeignKey("RecipientUserId").OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_PersonalNotifications_User");
  }
  var p=model.Entity<UserProfile>();
  p.Ignore(x=>x.Career);
  model.Ignore<UserCareerProfile>();
  p.Property(x=>x.CareerPresent).HasDefaultValue(false, "DF_UserProfiles_CareerPresent");
  p.Property(x=>x.CareerCity).HasColumnName("City").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerEducationLevel).HasColumnName("EducationLevel").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerUniversity).HasColumnName("University").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerMajor).HasColumnName("Major").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerGraduationYear).HasColumnName("GraduationYear").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerGpa).HasColumnName("Gpa").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerEmploymentStatus).HasColumnName("EmploymentStatus").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerYearsExperience).HasColumnName("YearsExperience").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerSkills).HasColumnName("Skills").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerLinkedinUrl).HasColumnName("LinkedinUrl").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerPortfolioUrl).HasColumnName("PortfolioUrl").HasColumnType("nvarchar(max)");
  p.Property(x=>x.CareerProfessionalSummary).HasColumnName("ProfessionalSummary").HasColumnType("nvarchar(4000)");
  p.ToTable("UserProfiles", t=>t.HasCheckConstraint("CK_UserProfiles_CareerPresence", "[CareerPresent]=1 OR ([City] IS NULL AND [EducationLevel] IS NULL AND [University] IS NULL AND [Major] IS NULL AND [GraduationYear] IS NULL AND [Gpa] IS NULL AND [EmploymentStatus] IS NULL AND [YearsExperience] IS NULL AND [Skills] IS NULL AND [LinkedinUrl] IS NULL AND [PortfolioUrl] IS NULL AND [ProfessionalSummary] IS NULL)"));
  if(retainLegacy)
  {
   var c=model.Entity<LegacyCareerProfileRecord>();
   c.ToTable("UserCareerProfiles");c.HasKey(x=>x.UserId).HasName("PK_UserCareerProfiles");
   c.Property(x=>x.UserId).HasMaxLength(450);
   c.HasOne<UserProfile>().WithOne().HasForeignKey<LegacyCareerProfileRecord>(x=>x.UserId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_UserCareerProfiles_UserProfiles_UserId");
   c.Property(x=>x.City).HasColumnType("nvarchar(max)");
   c.Property(x=>x.EducationLevel).HasColumnType("nvarchar(max)");
   c.Property(x=>x.University).HasColumnType("nvarchar(max)");
   c.Property(x=>x.Major).HasColumnType("nvarchar(max)");
   c.Property(x=>x.GraduationYear).HasColumnType("nvarchar(max)");
   c.Property(x=>x.Gpa).HasColumnType("nvarchar(max)");
   c.Property(x=>x.EmploymentStatus).HasColumnType("nvarchar(max)");
   c.Property(x=>x.YearsExperience).HasColumnType("nvarchar(max)");
   c.Property(x=>x.Skills).HasColumnType("nvarchar(max)");
   c.Property(x=>x.LinkedinUrl).HasColumnType("nvarchar(max)");
   c.Property(x=>x.PortfolioUrl).HasColumnType("nvarchar(max)");
   c.Property(x=>x.ProfessionalSummary).HasColumnType("nvarchar(4000)");
  }
  if(!retainLegacy)
  {
   string[] retired=["OrganizationFavorites","ServiceFavorites","TicketServiceFavorites","UserSavedPlaces","AdminNotifications","UserNotifications","TicketServiceWeeklyHours","TicketServiceClosedDates","TicketServiceSpecialHours"];
   foreach(var type in model.Model.GetEntityTypes().Where(e=>retired.Contains(e.GetTableName())).Select(e=>e.ClrType).ToArray()) model.Ignore(type);
  }
 }
}
public sealed class LegacyCareerProfileRecord
{
 public string UserId {get;set;}="";
 public string? City {get;set;}
 public string? EducationLevel {get;set;}
 public string? University {get;set;}
 public string? Major {get;set;}
 public string? GraduationYear {get;set;}
 public string? Gpa {get;set;}
 public string? EmploymentStatus {get;set;}
 public string? YearsExperience {get;set;}
 public string? Skills {get;set;}
 public string? LinkedinUrl {get;set;}
 public string? PortfolioUrl {get;set;}
 public string? ProfessionalSummary {get;set;}
}
