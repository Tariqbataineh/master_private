
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Wusool.Infrastructure.Persistence;

/// <summary>
/// Explicit opt-in; never enables migrations, payments or identity provisioning.
/// </summary>
public sealed record Consolidation136Settings(
    bool Enabled,
    bool ExpandedModelOnly = false,
    bool FinalModelOnly = false
);

public sealed class Consolidation136ModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
    {
        return context is WusoolDbContext db
            ? (
                context.GetType(),
                db.Uses136Compatibility,
                db.Uses136ExpandedModel,
                db.Uses136FinalModel,
                designTime
            )
            : (object)(context.GetType(), designTime);
    }
}

/// <summary>
/// Compatibility runtime model: the original entity keys, DTOs and Include graphs are mapped directly onto the canonical
/// tables (TPH for the discriminator tables, table splitting for the three column groups). No views, triggers or procedures.
/// </summary>
public static class Consolidation136Compatibility
{
    public static readonly string[] RetiredSources =
    [
        "TicketServiceWeeklyHours",
        "TicketServiceSpecialHours",
        "TicketServiceClosedDates"
    ];

    /// <summary>Entities mapped straight onto CatalogTerms / AccommodationNeeds / PersonalNotifications (TPH) instead of through views.</summary>
    public static readonly string[] TphSources = ["AccessibilityFeatures", "ServiceCategories", "BookingSupportNeeds", "InterviewSupport", "UserNotifications", "AdminNotifications", "OrganizationFavorites", "ServiceFavorites", "TicketServiceFavorites", "OrganizationTranslations", "BranchTranslations", "ServiceTranslations", "TicketServiceTranslations", "UserSavedPlaces"];

    public static readonly string[] Sources =
    [
        "TicketServiceWeeklyHours",
        "TicketServiceSpecialHours",
        "TicketServiceClosedDates",
        "OrganizationFavorites",
        "ServiceFavorites",
        "TicketServiceFavorites",
        "UserSavedPlaces",
        "UserNotifications",
        "AdminNotifications",
        "UserCareerProfiles",
        "BookingProposals",
        "SubscriptionEntitlements",
        "OrganizationTranslations",
        "BranchTranslations",
        "ServiceTranslations",
        "TicketServiceTranslations",
        "AccessibilityFeatures",
        "ServiceCategories",
        "BookingSupportNeeds",
        "InterviewSupport"
    ];

    public static void ConfigureLegacyOutput(ModelBuilder model)
    {
        foreach (
            var e in model.Model.GetEntityTypes()
                .Where(e =>
                    Sources.Contains(e.GetTableName()) ||
                    new[]
                    {
                        "UserProfiles",
                        "Bookings",
                        "Subscriptions"
                    }.Contains(e.GetTableName()))
                .ToArray()
        )
        {
            model.Entity(e.ClrType)
                .ToTable(
                    e.GetTableName()!,
                    t => t.UseSqlOutputClause(false)
                );
        }
    }

    private static void ConfigureCatalogTermsTph(ModelBuilder model)
    {
        RemoveSharedTable(model, "CatalogTerms");

        var root = model.Entity<Wusool.Domain.Schema.Catalog.CatalogTermRecord>();
        root.UseTphMappingStrategy();
        root.ToTable("CatalogTerms");
        root.HasDiscriminator<string>("Namespace")
            .HasValue<Wusool.Domain.Schema.Catalog.AccessibilityFeature>("accessibility-feature")
            .HasValue<Wusool.Domain.Schema.Catalog.ServiceCategory>("service-category");
        root.Property<string>("Namespace").HasColumnType("varchar(24)");
        root.Property(x => x.Code).HasMaxLength(200);
        root.Property(x => x.Name).HasMaxLength(1000);
        root.HasIndex("Namespace", nameof(Wusool.Domain.Schema.Catalog.CatalogTermRecord.Code)).IsUnique()
            .HasDatabaseName("UX_CatalogTerms_Namespace_Code");
        model.Entity<Wusool.Domain.Schema.Catalog.AccessibilityFeature>().ToTable("CatalogTerms");
        model.Entity<Wusool.Domain.Schema.Catalog.ServiceCategory>().ToTable("CatalogTerms");

        // AccommodationNeeds: discriminator ScopeKind; the legacy property Kind lives in column NeedKind.
        RemoveSharedTable(model, "AccommodationNeeds");
        var needs = model.Entity<Wusool.Domain.Schema.Bookings.AccommodationNeedRecord>();
        needs.UseTphMappingStrategy();
        needs.ToTable("AccommodationNeeds");
        needs.HasDiscriminator<string>("ScopeKind")
            .HasValue<Wusool.Domain.Schema.Bookings.BookingSupportNeed>("booking")
            .HasValue<Wusool.Domain.Schema.Recruitment.InterviewSupport>("interview");
        needs.Property<string>("ScopeKind").HasColumnType("varchar(12)");
        needs.Property(x => x.Kind).HasColumnName("NeedKind").HasMaxLength(200);
        model.Entity<Wusool.Domain.Schema.Bookings.BookingSupportNeed>().ToTable("AccommodationNeeds");
        model.Entity<Wusool.Domain.Schema.Recruitment.InterviewSupport>().ToTable("AccommodationNeeds");

        // SavedItems (organization / catalog-service / service favorites). New rows are native rows
        // (MigratedFromLegacy=0, no LegacyId). UserSavedPlace has a composite key and stays on its view.
        RemoveSharedTable(model, "SavedItems");
        var saved = model.Entity<Wusool.Domain.Schema.Personalization.SavedItemRecord>();
        saved.UseTphMappingStrategy();
        saved.ToTable("SavedItems");
        saved.HasDiscriminator<string>("Kind")
            .HasValue<Wusool.Domain.Schema.Personalization.OrganizationFavorite>("organization")
            .HasValue<Wusool.Domain.Schema.Personalization.ServiceFavorite>("catalog-service")
            .HasValue<Wusool.Domain.Schema.Personalization.TicketServiceFavorite>("service");
        saved.Property<string>("Kind").HasColumnType("varchar(20)");
        saved.Property<bool>("MigratedFromLegacy").HasDefaultValue(false).ValueGeneratedNever();
        saved.Property(x => x.UserId).HasMaxLength(450);
        model.Entity<Wusool.Domain.Schema.Personalization.OrganizationFavorite>().ToTable("SavedItems");
        model.Entity<Wusool.Domain.Schema.Personalization.ServiceFavorite>().ToTable("SavedItems")
            .Property(x => x.ServiceId).HasColumnName("CatalogServiceId");
        model.Entity<Wusool.Domain.Schema.Personalization.TicketServiceFavorite>().ToTable("SavedItems");

        // UserSavedPlace keeps its original composite-key shape in the legacy models; here it is re-parented under the
        // SavedItems root (its UserId becomes the root's, it gains the root's Id/Version/timestamps).
        var place = model.Model.FindEntityType(typeof(Wusool.Domain.Catalog.UserSavedPlace))!;
        foreach (var fk in place.GetDeclaredForeignKeys().Where(f => f.Properties.Any(p => p.Name == "UserId")).ToArray())
            place.RemoveForeignKey(fk);
        place.SetPrimaryKey((IReadOnlyList<Microsoft.EntityFrameworkCore.Metadata.IMutableProperty>?)null);
        foreach (var key in place.GetKeys().ToArray()) place.RemoveKey(key);
        foreach (var index in place.GetDeclaredIndexes().Where(i => i.Properties.Any(p => p.Name == "UserId")).ToArray())
            place.RemoveIndex(index);
        place.RemoveProperty("UserId");
        foreach (var name in new[] { "Id", "Version", "CreatedAt", "UpdatedAt" }) place.RemoveIgnored(name);
        place.BaseType = saved.Metadata;
        model.Entity<Wusool.Domain.Catalog.UserSavedPlace>().ToTable("SavedItems");
        saved.HasDiscriminator<string>("Kind").HasValue<Wusool.Domain.Catalog.UserSavedPlace>("branch");

        // LocalizedTexts: discriminator ResourceKind. The entity Id is the stored LegacyId (all 1041 rows carry one);
        // the row's own Id column is a surrogate generated here. The application never writes translations; if it
        // ever does, OrganizationId (NOT NULL, FK) must be supplied for branch/service/ticket-service rows.
        RemoveSharedTable(model, "LocalizedTexts");
        var texts = model.Entity<Wusool.Domain.Schema.Catalog.LocalizedTextRecord>();
        texts.UseTphMappingStrategy();
        texts.ToTable("LocalizedTexts");
        texts.HasDiscriminator<string>("ResourceKind")
            .HasValue<Wusool.Domain.Schema.Catalog.OrganizationTranslation>("organization")
            .HasValue<Wusool.Domain.Schema.Catalog.BranchTranslation>("branch")
            .HasValue<Wusool.Domain.Schema.Catalog.ServiceTranslation>("catalog-service")
            .HasValue<Wusool.Domain.Schema.Catalog.TicketServiceTranslation>("ticket-service");
        texts.Property<string>("ResourceKind").HasColumnType("varchar(20)");
        texts.Property(x => x.Id).HasColumnName("LegacyId");
        texts.Property<Guid>("RowId").HasColumnName("Id")
            .HasValueGenerator<Microsoft.EntityFrameworkCore.ValueGeneration.GuidValueGenerator>().ValueGeneratedOnAdd();
        texts.Property(x => x.Language).HasMaxLength(200);
        texts.Property(x => x.Name).HasMaxLength(1000);
        model.Entity<Wusool.Domain.Schema.Catalog.OrganizationTranslation>().ToTable("LocalizedTexts");
        model.Entity<Wusool.Domain.Schema.Catalog.BranchTranslation>().ToTable("LocalizedTexts");
        model.Entity<Wusool.Domain.Schema.Catalog.ServiceTranslation>().ToTable("LocalizedTexts")
            .Property(x => x.ServiceId).HasColumnName("CatalogServiceId");
        model.Entity<Wusool.Domain.Schema.Catalog.ServiceTranslation>().Property(x => x.Instructions).HasColumnName("Instructions");
        model.Entity<Wusool.Domain.Schema.Catalog.TicketServiceTranslation>().ToTable("LocalizedTexts");
        model.Entity<Wusool.Domain.Schema.Catalog.TicketServiceTranslation>().Property(x => x.Instructions).HasColumnName("Instructions");

        // PersonalNotifications: discriminator SourceKind; owner/recipient properties share column RecipientUserId.
        RemoveSharedTable(model, "PersonalNotifications");
        var notes = model.Entity<Wusool.Domain.Communication.PersonalNotificationRecord>();
        notes.UseTphMappingStrategy();
        notes.ToTable("PersonalNotifications");
        notes.HasDiscriminator<string>("SourceKind")
            .HasValue<Wusool.Domain.Communication.UserNotification>("user")
            .HasValue<Wusool.Domain.Schema.Communication.AdminNotification>("admin");
        notes.Property<string>("SourceKind").HasColumnType("varchar(8)");
        notes.Property(x => x.Title).HasMaxLength(1000);
        model.Entity<Wusool.Domain.Communication.UserNotification>().Property(x => x.OwnerId)
            .HasColumnName("RecipientUserId").HasMaxLength(450);
        model.Entity<Wusool.Domain.Schema.Communication.AdminNotification>().Property(x => x.RecipientId)
            .HasColumnName("RecipientUserId").HasMaxLength(450);
        model.Entity<Wusool.Domain.Communication.UserNotification>().ToTable("PersonalNotifications");
        model.Entity<Wusool.Domain.Schema.Communication.AdminNotification>().ToTable("PersonalNotifications");
    }

    /// <summary>
    /// BookingProposal is a column group inside the Bookings row (table splitting). The optional dependent exists when its
    /// columns are non-null; the stored flag Bookings.ProposalPresent is maintained by WusoolDbContext.SyncPresenceFlags.
    /// </summary>
    private static void ConfigureBookingProposalSplit(ModelBuilder model)
    {
        var booking = model.Model.FindEntityType(typeof(Wusool.Domain.Bookings.Booking))!;
        string[] shadow =
        [
            "ProposalBranchId", "ProposalOrganizationId", "ProposalServiceId", "ProposalDate", "ProposalTime",
            "ProposalRequiresAssistant", "ProposalReason", "ProposalCreatedAt", "ProposalExpiresAt"
        ];
        // The expanded model describes these columns as shadow properties of Booking; the dependent entity owns them now.
        bool IsShadow(Microsoft.EntityFrameworkCore.Metadata.IMutableProperty p) => shadow.Contains(p.Name);
        foreach (var fk in booking.GetDeclaredForeignKeys().Where(f => f.Properties.Any(IsShadow)).ToArray())
            booking.RemoveForeignKey(fk);
        foreach (var index in booking.GetDeclaredIndexes().Where(i => i.Properties.Any(IsShadow)).ToArray())
            booking.RemoveIndex(index);
        foreach (var name in shadow) booking.RemoveProperty(name);

        var p = model.Entity<Wusool.Domain.Bookings.BookingProposal>();
        p.ToTable("Bookings");
        p.Property(x => x.BookingId).HasColumnName("Id");
        p.Property(x => x.BranchId).HasColumnName("ProposalBranchId");
        p.Property(x => x.OrganizationId).HasColumnName("ProposalOrganizationId");
        p.Property(x => x.ServiceId).HasColumnName("ProposalServiceId");
        p.Property(x => x.Date).HasColumnName("ProposalDate");
        p.Property(x => x.Time).HasColumnName("ProposalTime");
        p.Property(x => x.RequiresAssistant).HasColumnName("ProposalRequiresAssistant");
        p.Property(x => x.Reason).HasColumnName("ProposalReason");
        p.Property(x => x.CreatedAt).HasColumnName("ProposalCreatedAt");
        p.Property(x => x.ExpiresAt).HasColumnName("ProposalExpiresAt");
    }

    /// <summary>
    /// UserCareerProfile is a required column group inside the UserProfiles row (the application always creates it with the
    /// profile). The stored flag UserProfiles.CareerPresent is maintained by WusoolDbContext.SyncPresenceFlags.
    /// </summary>
    private static void ConfigureUserCareerSplit(ModelBuilder model)
    {
        var profile = model.Model.FindEntityType(typeof(Wusool.Domain.Profiles.UserProfile))!;
        string[] shadow =
        [
            "City", "EducationLevel", "University", "Major", "GraduationYear", "Gpa", "EmploymentStatus",
            "YearsExperience", "Skills", "LinkedinUrl", "PortfolioUrl", "ProfessionalSummary"
        ];
        bool IsShadow(Microsoft.EntityFrameworkCore.Metadata.IMutableProperty p) => shadow.Contains(p.Name);
        foreach (var fk in profile.GetDeclaredForeignKeys().Where(f => f.Properties.Any(IsShadow)).ToArray())
            profile.RemoveForeignKey(fk);
        foreach (var index in profile.GetDeclaredIndexes().Where(i => i.Properties.Any(IsShadow)).ToArray())
            profile.RemoveIndex(index);
        foreach (var name in shadow) profile.RemoveProperty(name);

        model.Entity<Wusool.Domain.Profiles.UserCareerProfile>().ToTable("UserProfiles");
        model.Entity<Wusool.Domain.Profiles.UserProfile>().Navigation(x => x.Career).IsRequired();
    }

    /// <summary>
    /// SubscriptionEntitlements is a required column group inside the Subscriptions row (created together with it by every
    /// code path). The stored flag Subscriptions.EntitlementPresent is maintained by WusoolDbContext.SyncPresenceFlags.
    /// </summary>
    private static void ConfigureSubscriptionEntitlementsSplit(ModelBuilder model)
    {
        var sub = model.Model.FindEntityType(typeof(Wusool.Domain.Billing.Subscription))!;
        string[] names = ["Branches", "OrganizationUsers", "AiAnalysesPerMonth", "ServiceManagement", "BookingManagement", "QueueManagement", "AccessibilityEvidence", "Reporting", "AuditHistory"];
        var shadow = names.Select(n => "Entitlement" + n).ToArray();
        bool IsShadow(Microsoft.EntityFrameworkCore.Metadata.IMutableProperty p) => shadow.Contains(p.Name);
        foreach (var fk in sub.GetDeclaredForeignKeys().Where(f => f.Properties.Any(IsShadow)).ToArray())
            sub.RemoveForeignKey(fk);
        foreach (var index in sub.GetDeclaredIndexes().Where(i => i.Properties.Any(IsShadow)).ToArray())
            sub.RemoveIndex(index);
        foreach (var name in shadow) sub.RemoveProperty(name);

        var e = model.Entity<Wusool.Domain.Billing.SubscriptionEntitlements>();
        e.ToTable("Subscriptions");
        e.Property(x => x.SubscriptionId).HasColumnName("Id");
        foreach (var n in names) e.Property(n).HasColumnName("Entitlement" + n);
        model.Entity<Wusool.Domain.Billing.Subscription>().Navigation(x => x.Entitlements).IsRequired();
    }

    private static void RemoveSharedTable(ModelBuilder model, string name)
    {
        // The expanded model describes each canonical table as a dictionary entity; here real entities own it.
        var shared = model.Model.FindEntityType(name);
        if (shared == null) return;
        foreach (var fk in model.Model.GetEntityTypes()
                     .SelectMany(e => e.GetDeclaredForeignKeys())
                     .Where(f => f.PrincipalEntityType == shared || f.DeclaringEntityType == shared)
                     .ToArray())
            fk.DeclaringEntityType.RemoveForeignKey(fk);
        model.Model.RemoveEntityType(shared);
    }

    public static void Configure(ModelBuilder model)
    {
        foreach (
            var name in new[]
            {
                "UserProfiles",
                "Bookings",
                "Subscriptions"
            }
        )
        {
            model.Entity(
                    model.Model.GetEntityTypes()
                        .Single(e => e.GetTableName() == name)
                        .ClrType
                )
                .ToTable(
                    name,
                    t => t.UseSqlOutputClause(false)
                );
        }

        ConfigureCatalogTermsTph(model);
        ConfigureBookingProposalSplit(model);
        ConfigureUserCareerSplit(model);
        ConfigureSubscriptionEntitlementsSplit(model);

        // Tier 2a: these three views were WHERE 1=0 (always empty, never used by any page); their entities are not mapped.
        foreach (var entity in model.Model.GetEntityTypes()
                     .Where(e => RetiredSources.Contains(e.GetTableName()))
                     .ToArray())
            model.Ignore(entity.ClrType);
    }
}
