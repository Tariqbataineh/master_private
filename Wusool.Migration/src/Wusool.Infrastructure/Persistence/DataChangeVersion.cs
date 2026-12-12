using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Wusool.Infrastructure.Persistence;

/// <summary>
/// A number that changes whenever data shown to many people may have changed
/// (catalog, branches, services, reviews, announcements, ...). Server caches use it
/// in their keys, so a cached answer is dropped as soon as such a write succeeds.
/// </summary>
public sealed class DataChangeVersion
{
    // One process-wide counter, so every DbContext (whoever configured it) invalidates the same caches.
    static long value = DateTime.UtcNow.Ticks;
    public long Current => Interlocked.Read(ref value);
    public static void Bump() => Interlocked.Increment(ref value);
}

/// <summary>
/// Watches every write command EF Core sends (SaveChanges, ExecuteUpdate/Delete, raw SQL)
/// and bumps <see cref="DataChangeVersion"/> unless the write only touches tables that
/// never affect shared read data (audit trail, sessions, notifications, bookings, tracking, ...).
/// </summary>
public sealed partial class DataChangeInterceptor : DbCommandInterceptor
{
    public static readonly DataChangeInterceptor Instance = new();
    // Direct writes, and the compatibility-mode stored procedures (EXEC [usp136_<Table>_insert|update|delete]).
    [GeneratedRegex(@"\b(?:INSERT\s+INTO|UPDATE|DELETE\s+FROM|DELETE|MERGE(?:\s+INTO)?|EXEC(?:UTE)?)\s+(?:\[?\w+\]?\.)?\[?(\w+)\]?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WriteTarget();

    // v136_Branches / usp136_Branches_update -> Branches
    [GeneratedRegex(@"^(?:v|usp)\d*_|_(?:insert|update|delete|upsert)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Wrapper();

    [GeneratedRegex(@"^(AuditEvents|SecurityEvents|AccountSessions|AccountSecurityStates|ActivityEvents|AnnouncementReads|DeliveryOutbox|PaymentProviderEvents|AspNetUser\w*|\w*Notifications|OutdoorTracking\w*|Booking\w*|Queue\w*|\w*Preferences|\w*PreferenceSelections?|UserAccessNeedSelections?|ErrorReports?|Incident\w*|AiAnalysisJobs|AutomationRuns)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Unrelated();

    /// <summary>True when the SQL writes to a table that shared read data may depend on.</summary>
    public static bool IsSharedWrite(string? sql)
    {
        if (string.IsNullOrEmpty(sql)) return false;
        foreach (Match m in WriteTarget().Matches(sql))
            if (!Unrelated().IsMatch(Wrapper().Replace(m.Groups[1].Value, ""))) return true;
        return false;
    }

    static void Inspect(DbCommand command)
    {
        if (IsSharedWrite(command.CommandText)) DataChangeVersion.Bump();
    }

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result) { Inspect(command); return result; }
    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default) { Inspect(command); return ValueTask.FromResult(result); }
    // SaveChanges batches (with OUTPUT clauses) run as readers.
    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result) { Inspect(command); return result; }
    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default) { Inspect(command); return ValueTask.FromResult(result); }
}
