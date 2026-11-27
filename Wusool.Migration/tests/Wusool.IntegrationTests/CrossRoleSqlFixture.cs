using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Wusool.IntegrationTests;

[CollectionDefinition("WusoolCrossRoleSqlSerial", DisableParallelization = true)]
public sealed class CrossRoleSqlCollection { }

// Only use a pre-provisioned, guarded SQL Server test clone. Never create or migrate databases here.
internal sealed class CrossRoleSqlFixture : IDisposable
{
    private readonly SqlConnection connection;
    private readonly SqlFixtureLedger ledger;
    private bool disposed;
    public ProfileSqliteFixture Fixture { get; }

    private CrossRoleSqlFixture(Action<IServiceCollection>? customize, bool accounts, bool registration, bool ai)
    {
        if (Environment.GetEnvironmentVariable("WUSOOL_FINAL_SQL_FIXTURES") != "DESKTOP-D59CRII/Wusool_Dev/isolated-test-only")
            throw new InvalidOperationException("Explicit isolated SQL approval gate required.");
        if (Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE") != "cross-role")
            throw new InvalidOperationException("Cross-role tests require WUSOOL_USER_SQL_EVIDENCE=cross-role.");

        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Wusool.slnx"))) root = root.Parent;
        if (root == null) throw new InvalidOperationException("Solution root not found.");
        var folder = Path.Combine(root.FullName, "compatibility", "cross-role-sql");
        using var journal = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "database-journal.json")));
        if (!journal.RootElement.GetProperty("Ready").GetBoolean()) throw new InvalidOperationException("SQL clone is not ready.");
        var name = journal.RootElement.GetProperty("TemporaryDatabase").GetString()!;
        if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^Wusool_UserPortal_Test_[a-f0-9]{32}$"))
            throw new InvalidOperationException("SQL test database name rejected.");
        foreach (var previous in Directory.GetFiles(folder, "fixtures-*.json"))
        {
            using var old = JsonDocument.Parse(File.ReadAllText(previous));
            if (!old.RootElement.GetProperty("cleanupSucceeded").GetBoolean())
                throw new InvalidOperationException("Uncleaned SQL fixture exists; manual recovery required: " + Path.GetFileName(previous));
        }
        var config = new ConfigurationBuilder().AddUserSecrets<Program>().Build();
        var original = new SqlConnectionStringBuilder(config.GetConnectionString("Wusool"));
        if (original.InitialCatalog != "Wusool_Dev" || !original.IntegratedSecurity ||
            !new[] { ".", "DESKTOP-D59CRII", "localhost", "(local)" }.Contains(original.DataSource, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unexpected development SQL connection.");
        var test = new SqlConnectionStringBuilder(original.ConnectionString) { InitialCatalog = name, ApplicationName = "Wusool.CrossRole.TEST-ONLY" };
        connection = new SqlConnection(test.ConnectionString);
        connection.Open();
        try
        {
            UserPortalFinalDatabase.Guard(connection, name).GetAwaiter().GetResult();
            ledger = new SqlFixtureLedger(Path.Combine(folder, "fixtures-" + Guid.NewGuid().ToString("N") + ".json"));
            ledger.Initialize(connection).GetAwaiter().GetResult();
            try
            {
                Fixture = new ProfileSqliteFixture(customize: customize, accounts: accounts, registration: registration, ai: ai,
                    sqlTestDatabase: name, fixtureJournal: ledger);
            }
            catch
            {
                ledger.Cleanup(connection).GetAwaiter().GetResult();
                throw;
            }
        }
        catch { connection.Dispose(); throw; }
    }

    public static CrossRoleSqlFixture Create(Action<IServiceCollection>? customize = null, bool accounts = false,
        bool registration = false, bool ai = false) => new(customize, accounts, registration, ai);

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try { Fixture.Dispose(); }
        finally
        {
            try { ledger.Cleanup(connection).GetAwaiter().GetResult(); }
            finally { connection.Dispose(); }
        }
    }
}
