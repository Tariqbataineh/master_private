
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
/// Typed SQL views retain original entity keys, DTOs and Include graphs.
/// Each view is backed exclusively by the approved canonical SQL tables.
/// </summary>
public static class Consolidation136Compatibility
{
    private static IReadOnlyList<string> ProcedureParameters(
        string source,
        string operation)
    {
        var sql = Consolidation136Sql.Read("30-compatibility.sql");

        var start = sql.IndexOf(
            "CREATE PROCEDURE dbo.[usp136_" + source + "_" + operation + "] ",
            StringComparison.Ordinal
        );

        if (start < 0)
            throw new InvalidOperationException(
                "Compatibility procedure definition missing"
            );

        var end = sql.IndexOf(
            " AS BEGIN",
            start,
            StringComparison.Ordinal
        );

        return System.Text.RegularExpressions.Regex
            .Matches(sql[start..end], @"@(\w+)")
            .Select(m => m.Groups[1].Value)
            .ToArray();
    }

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

        foreach (
            var entity in model.Model.GetEntityTypes()
                .Where(e => Sources.Contains(e.GetTableName()))
                .ToArray()
        )
        {
            var source = entity.GetTableName()!;
            var b = model.Entity(entity.ClrType);

            b.ToTable(
                "v136_" + source,
                t => t.ExcludeFromMigrations()
            ).ToView("v136_" + source);

            b.InsertUsingStoredProcedure(
                "usp136_" + source + "_insert",
                sp =>
                {
                    foreach (
                        var name in ProcedureParameters(source, "insert")
                    )
                    {
                        var p = entity.FindProperty(name)
                            ?? throw new InvalidOperationException(
                                "Unknown procedure parameter: " + name
                            );

                        sp.HasParameter(
                            p.Name,
                            parameter =>
                            {
                                if (p.ValueGenerated.HasFlag(ValueGenerated.OnAdd))
                                    parameter.IsInputOutput();
                            }
                        );
                    }
                }
            );

            b.UpdateUsingStoredProcedure(
                "usp136_" + source + "_update",
                sp =>
                {
                    foreach (
                        var name in ProcedureParameters(source, "update")
                    )
                    {
                        if (name == "RowsAffected")
                        {
                            sp.HasRowsAffectedParameter(
                                parameter => parameter.HasName(name)
                            );
                            continue;
                        }

                        if (name.StartsWith("Original_"))
                        {
                            sp.HasOriginalValueParameter(
                                name[9..],
                                parameter => parameter.HasName(name)
                            );
                        }
                        else
                        {
                            sp.HasParameter(name);
                        }
                    }
                }
            );

            b.DeleteUsingStoredProcedure(
                "usp136_" + source + "_delete",
                sp =>
                {
                    foreach (
                        var name in ProcedureParameters(source, "delete")
                    )
                    {
                        if (name == "RowsAffected")
                        {
                            sp.HasRowsAffectedParameter(
                                parameter => parameter.HasName(name)
                            );
                        }
                        else
                        {
                            sp.HasOriginalValueParameter(
                                name[9..],
                                parameter => parameter.HasName(name)
                            );
                        }
                    }
                }
            );

            entity.SetAnnotation(
                "Wusool:CanonicalCompatibilitySource",
                source
            );
        }
    }
}

/// <summary>
/// Fail closed before application commands if a configuration flag is enabled too early.
/// Checks deployment readiness without bypassing authorization.
/// </summary>
public sealed class Consolidation136ReadinessInterceptor : DbConnectionInterceptor
{
    private const string Sql = """
SELECT CASE
WHEN
    DB_NAME() = N'Wusool_Dev'

    AND CONVERT(
        nvarchar(128),
        SERVERPROPERTY('MachineName')
    ) = N'DESKTOP-D59CRII'

    AND SERVERPROPERTY('InstanceName') IS NULL

    AND EXISTS
    (
        SELECT 1
        FROM sys.extended_properties
        WHERE class = 0
          AND name = N'Wusool.Architecture136'
          AND CONVERT(nvarchar(100), value) = N'compatibility-ready'
    )

    AND
    (
        SELECT COUNT(*)
        FROM sys.views
        WHERE schema_id = SCHEMA_ID('dbo')
          AND name IN
          (
              'v136_TicketServiceWeeklyHours',
              'v136_TicketServiceSpecialHours',
              'v136_TicketServiceClosedDates',
              'v136_OrganizationFavorites',
              'v136_ServiceFavorites',
              'v136_TicketServiceFavorites',
              'v136_UserSavedPlaces',
              'v136_UserNotifications',
              'v136_AdminNotifications',
              'v136_UserCareerProfiles',
              'v136_BookingProposals',
              'v136_SubscriptionEntitlements',
              'v136_OrganizationTranslations',
              'v136_BranchTranslations',
              'v136_ServiceTranslations',
              'v136_TicketServiceTranslations',
              'v136_AccessibilityFeatures',
              'v136_ServiceCategories',
              'v136_BookingSupportNeeds',
              'v136_InterviewSupport'
          )
    ) = 20

    AND
    (
        -- Original approved database layouts.
        (
            SELECT COUNT(*)
            FROM sys.tables
            WHERE is_ms_shipped = 0
        ) IN (136, 156)

        OR

        -- Approved layouts plus the SQL-backed private file table.
        (
            (
                SELECT COUNT(*)
                FROM sys.tables
                WHERE is_ms_shipped = 0
            ) IN (137, 157)

            AND OBJECT_ID(
                N'dbo.PrivateStoredFiles',
                N'U'
            ) IS NOT NULL

            AND EXISTS
            (
                SELECT 1
                FROM dbo.__EFMigrationsHistory
                WHERE MigrationId =
                    N'20261110120000_AddPrivateStoredFilesSql'
            )
        )

        OR

        -- Approved layout after the retired admin-builder tables were dropped (18 fewer).
        (
            (
                SELECT COUNT(*)
                FROM sys.tables
                WHERE is_ms_shipped = 0
            ) IN (119, 139)

            AND OBJECT_ID(
                N'dbo.PrivateStoredFiles',
                N'U'
            ) IS NOT NULL

            AND EXISTS
            (
                SELECT 1
                FROM dbo.__EFMigrationsHistory
                WHERE MigrationId =
                    N'20261118120000_RetireAdminBuilders'
            )
        )

        OR

        -- Approved layout after the database audit dropped 8 unused empty tables.
        (
            (
                SELECT COUNT(*)
                FROM sys.tables
                WHERE is_ms_shipped = 0
            ) IN (111, 131)

            AND OBJECT_ID(
                N'dbo.PrivateStoredFiles',
                N'U'
            ) IS NOT NULL

            AND EXISTS
            (
                SELECT 1
                FROM dbo.__EFMigrationsHistory
                WHERE MigrationId =
                    N'20261119090000_RetireUnusedTables'
            )
        )

        OR

        -- Approved layout after import provenance and unused Identity tables were retired (7 fewer).
        (
            (
                SELECT COUNT(*)
                FROM sys.tables
                WHERE is_ms_shipped = 0
            ) IN (104, 124)

            AND OBJECT_ID(
                N'dbo.PrivateStoredFiles',
                N'U'
            ) IS NOT NULL

            AND EXISTS
            (
                SELECT 1
                FROM dbo.__EFMigrationsHistory
                WHERE MigrationId =
                    N'20261122090000_RetireImportProvenanceAndUnusedIdentity'
            )
        )

        OR

        -- Approved layout after 6 event tables merged into ActivityEvents and 3 preference tables into UserPreferences (7 fewer).
        (
            (
                SELECT COUNT(*)
                FROM sys.tables
                WHERE is_ms_shipped = 0
            ) IN (97, 117)

            AND OBJECT_ID(
                N'dbo.ActivityEvents',
                N'U'
            ) IS NOT NULL

            AND OBJECT_ID(
                N'dbo.UserPreferences',
                N'U'
            ) IS NOT NULL

            AND EXISTS
            (
                SELECT 1
                FROM dbo.__EFMigrationsHistory
                WHERE MigrationId =
                    N'20261122120000_MergeActivityEventsAndUserPreferences'
            )
        )

        OR

        -- Approved layout after the removed Documents feature's empty table was dropped (1 fewer).
        (
            (
                SELECT COUNT(*)
                FROM sys.tables
                WHERE is_ms_shipped = 0
            ) IN (96, 116)

            AND OBJECT_ID(
                N'dbo.ActivityEvents',
                N'U'
            ) IS NOT NULL

            AND EXISTS
            (
                SELECT 1
                FROM dbo.__EFMigrationsHistory
                WHERE MigrationId =
                    N'20261122150000_RetireOrganizationDocuments'
            )
        )
    )

THEN 1
ELSE 0
END
""";

    public override void ConnectionOpened(
        DbConnection connection,
        ConnectionEndEventData eventData)
    {
        using var cmd = connection.CreateCommand();

        cmd.CommandTimeout = 10;
        cmd.CommandText = Sql;

        if (Convert.ToInt32(cmd.ExecuteScalar()) != 1)
            throw NotReady();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var cmd = connection.CreateCommand();

        cmd.CommandTimeout = 10;
        cmd.CommandText = Sql;

        // A connection must pass readiness before EF can use it. The SQL command
        // timeout bounds this check independently of the request's cancellation.
        var result = await cmd.ExecuteScalarAsync(CancellationToken.None);

        if (Convert.ToInt32(result) != 1)
            throw NotReady();
    }

    private static InvalidOperationException NotReady()
    {
        return new InvalidOperationException(
            "136-table cutover is not approved/reconciled on the expected database. " +
            "No business commands may execute in compatibility mode."
        );
    }
}
