
using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Wusool.Infrastructure.Persistence;

public sealed class WusoolDbContextFactory
    : IDesignTimeDbContextFactory<WusoolDbContext>
{
    public WusoolDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__Wusool");

        var options = new DbContextOptionsBuilder<WusoolDbContext>();

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            // Schema scaffolding can run without a database connection.
            options.UseSqlServer();
        }
        else
        {
            options.UseSqlServer(connectionString);
        }

        return new WusoolDbContext(
            options.Options,
            new Consolidation136Settings(
                false,
                args.Contains("--136-expand"),
                args.Contains("--136-final")
            )
        );
    }
}
