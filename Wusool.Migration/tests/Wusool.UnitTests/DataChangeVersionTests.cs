using Microsoft.Data.SqlClient;
using Wusool.Infrastructure.Persistence;

namespace Wusool.UnitTests;

public sealed class DataChangeVersionTests
{
    static bool Bumps(string sql) => DataChangeInterceptor.IsSharedWrite(sql);

    [Fact]
    public void A_shared_write_command_changes_the_version()
    {
        var version = new DataChangeVersion();
        var before = version.Current;
        using var command = new SqlCommand("EXEC [usp136_Branches_update] @p0;");
        DataChangeInterceptor.Instance.NonQueryExecuted(command, null!, 1);
        Assert.True(version.Current > before);
    }

    [Theory]
    [InlineData("SET NOCOUNT ON; INSERT INTO [Branches] ([Id]) VALUES (@p0);")]
    [InlineData("UPDATE [b] SET [b].[Name] = @p FROM [Branches] AS [b]")]
    [InlineData("DELETE FROM [Announcements] WHERE [Id] = @p0")]
    [InlineData("SET NOCOUNT ON; EXEC [usp136_OrganizationFavorites_insert] @p0 OUTPUT, @p1;")]
    [InlineData("EXEC [dbo].[usp136_Announcements_update] @p0;")]
    [InlineData("UPDATE [v136_TicketServices] SET [Name] = @p0")]
    public void Shared_data_writes_change_the_version(string sql) => Assert.True(Bumps(sql));

    [Theory]
    [InlineData("SELECT [o].[Id] FROM [Organizations] AS [o]")]
    [InlineData("SET NOCOUNT ON; INSERT INTO [AuditEvents] ([Id]) VALUES (@p0);")]
    [InlineData("INSERT INTO [SecurityEvents] ([Id]) VALUES (@p0); INSERT INTO [AccountSessions] ([Id]) VALUES (@p1);")]
    [InlineData("EXEC [usp136_AuditEvents_insert] @p0;")]
    [InlineData("UPDATE [AspNetUsers] SET [SecurityStamp] = @p0")]
    public void Reads_and_private_bookkeeping_do_not(string sql) => Assert.False(Bumps(sql));
}
